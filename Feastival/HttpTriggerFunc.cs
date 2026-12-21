using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using System.Text.Json;
using System.Web;

namespace Feastival.Feastival
{
    public class HttpTriggerFunc(ILogger<HttpTriggerFunc> logger, TimeProvider timeProvider)
    {
        private readonly ILogger<HttpTriggerFunc> _logger = logger;
        private readonly TimeProvider _timeProvider = timeProvider;
        private const string ISO_DATE_FORMAT = "yyyy-MM-dd";
        private static readonly TimeZoneInfo CENTRAL_TIME_ZONE = FindCentralTimeZone();
        private static string NormalizeDateSeparator(string date) => date.Replace('/', '-');
        private const string FilterToday = "TODAY";
        private const string FilterRange = "RANGE";
        private const string FilterYear = "YEAR";
        private const string FilterMonthDay = "MONTH-DAY";
        public static readonly string FILTER_MESSAGE =
            "Please provide a filter in the query string, e.g. ?filter=04-15 or ?filter=04/15"
            + " for April 15th or ?filter=02 for February. "
            + "Partial months are also supported, e.g. ?filter=1 for February 10th - 19th. "
            + "Partial days are also supported, e.g., ?filter=05-0 for May 1st - 9th.";
        public static readonly string START_DATE_MESSAGE =
            "Please provide a valid startDate in the query string MM-dd or MM/dd, e.g. ?startDate=04-15 or ?startDate=04/15";
        public static readonly string DATA_ERROR_MESSAGE =
            "Food day data could not be loaded. Please try again later.";
        public static string MissingYearMessage(int year) =>
            $"No food day data is available for {year} yet.";
        public static readonly string END_DATE_MESSAGE =
            "Please provide a valid endDate in the query string MM-dd or MM/dd, e.g. ?endDate=04-15 or ?endDate=04/15";

        // If running in development use the AzureWebJobsScriptRoot instead of basePath
        // basePath comes from the FunctionContext
        private static string GetJsonFilePath(string basePath, int year)
        {
            var devBasePath = Environment.GetEnvironmentVariable("AzureWebJobsScriptRoot");
            return Path.Combine(devBasePath ?? basePath, "data", $"{year}.json");
        }

        // Prefer the IANA id; fall back to the Windows id on hosts without ICU time zone data
        private static TimeZoneInfo FindCentralTimeZone() =>
            TimeZoneInfo.TryFindSystemTimeZoneById("America/Chicago", out var timeZone)
                ? timeZone
                : TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");

        private DateTime GetCentralToday() =>
            TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), CENTRAL_TIME_ZONE).Date;

        private string GetData(string basePath, int year)
        {
            var filePath = GetJsonFilePath(basePath, year);
            _logger.LogDebug("File path: {FilePath}", filePath);

            if (!File.Exists(filePath))
            {
                throw new MissingYearDataException(year);
            }

            var jsonString = File.ReadAllText(filePath);
            _logger.LogDebug("JSON: {JsonString}", jsonString);

            return jsonString;
        }

        private static Dictionary<string, List<string>> Deserialize(string jsonString) =>
            JsonSerializer.Deserialize<Dictionary<string, List<string>>>(jsonString) ?? [];

        // Loads every year file a range touches. The start year's file must exist;
        // a later year without a file is skipped, so its days come back empty.
        private Dictionary<string, List<string>> GetRangeData(string basePath, int startYear, int endYear)
        {
            var data = Deserialize(GetData(basePath, startYear));

            for (int year = startYear + 1; year <= endYear; year++)
            {
                var filePath = GetJsonFilePath(basePath, year);
                if (!File.Exists(filePath))
                {
                    _logger.LogWarning("No food day data for {Year}; those days will be empty", year);
                    continue;
                }

                foreach (var (date, names) in Deserialize(GetData(basePath, year)))
                {
                    data[date] = names;
                }
            }

            return data;
        }

        private static bool TryParseMonthDay(string monthDay, int year, out DateTime date) =>
            DateTime.TryParseExact($"{year}-{NormalizeDateSeparator(monthDay)}", ISO_DATE_FORMAT,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

        // An end date earlier in the calendar than the start date wraps into the next year,
        // e.g. 12-30 through 01-01
        private static bool TryParseEndDate(string monthDay, DateTime startDate, out DateTime endDate)
        {
            if (TryParseMonthDay(monthDay, startDate.Year, out endDate) && endDate >= startDate)
            {
                return true;
            }

            return TryParseMonthDay(monthDay, startDate.Year + 1, out endDate);
        }

        private IActionResult BuildResult(string basePath,
            string timeSpan, string startDate = "", string endDate = "")
        {
            _logger
                .LogInformation("{TimeSpan} startDate: {StartDate} endDate: {EndDate}",
                HttpUtility.UrlEncode(timeSpan),
                HttpUtility.UrlEncode(startDate),
                HttpUtility.UrlEncode(endDate));
            Dictionary<string, List<string>> data;

            try
            {
                if (timeSpan == FilterRange)
                {
                    var start = DateTime.ParseExact(startDate, ISO_DATE_FORMAT, CultureInfo.InvariantCulture);
                    var end = DateTime.ParseExact(endDate, ISO_DATE_FORMAT, CultureInfo.InvariantCulture);
                    // Validate before reading files so a bad range gets its own message
                    Helper.ValidateRange(start, end);
                    data = Helper.FilterRange(GetRangeData(basePath, start.Year, end.Year), startDate, endDate);
                }
                else
                {
                    // Today, the year and month-day filters all read the current year's file in Central time
                    data = Deserialize(GetData(basePath, GetCentralToday().Year));

                    if (timeSpan != FilterYear)
                    {
                        data = Helper.Filter(data, startDate);
                    }
                }
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning("Rejected request: {Message}", ex.Message);
                return new BadRequestObjectResult(ex.Message);
            }
            catch (MissingYearDataException ex)
            {
                _logger.LogWarning("No data file for {Year}", ex.Year);
                return new BadRequestObjectResult(ex.Message);
            }
            catch (Exception ex)
            {
                // Log the details, but don't send exception text (such as file paths) to callers
                _logger.LogError(ex, "Failed to build {TimeSpan} result", HttpUtility.UrlEncode(timeSpan));
                return new ObjectResult(DATA_ERROR_MESSAGE) { StatusCode = StatusCodes.Status500InternalServerError };
            }

            var result = new OkObjectResult(data);
            result.ContentTypes.Add("application/json");

            return result;
        }

        [Function("today")]
        public IActionResult RunToday([HttpTrigger(AuthorizationLevel.Anonymous, "get", "post")] HttpRequest req,
    FunctionContext executionContext)
        {
            return BuildResult(executionContext.FunctionDefinition.PathToAssembly,
                FilterToday, GetCentralToday().ToString("MM-dd", CultureInfo.InvariantCulture));
        }

        [Function("range")]
        public IActionResult RunRange([HttpTrigger(AuthorizationLevel.Anonymous, "get", "post")] HttpRequest req,
    FunctionContext executionContext)
        {
            string? startDate = req.Query["startDate"];
            string? endDate = req.Query["endDate"];

            if (string.IsNullOrEmpty(startDate))
            {
                return new BadRequestObjectResult(START_DATE_MESSAGE);
            }

            if (string.IsNullOrEmpty(endDate))
            {
                return new BadRequestObjectResult(END_DATE_MESSAGE);
            }

            // The start date is in the current year in Central time, where the site's users are
            if (!TryParseMonthDay(startDate, GetCentralToday().Year, out var startDateParsed))
            {
                return new BadRequestObjectResult(START_DATE_MESSAGE);
            }

            if (!TryParseEndDate(endDate, startDateParsed, out var endDateParsed))
            {
                return new BadRequestObjectResult(END_DATE_MESSAGE);
            }

            return BuildResult(executionContext.FunctionDefinition.PathToAssembly,
                FilterRange,
                startDateParsed.ToString(ISO_DATE_FORMAT, CultureInfo.InvariantCulture),
                endDateParsed.ToString(ISO_DATE_FORMAT, CultureInfo.InvariantCulture));
        }

        [Function("year")]
        public IActionResult RunYear([HttpTrigger(AuthorizationLevel.Anonymous, "get", "post")] HttpRequest req,
    FunctionContext executionContext)
        {
            return BuildResult(executionContext.FunctionDefinition.PathToAssembly,
                FilterYear);
        }

        [Function("month-day")]
        public IActionResult RunMonthDay([HttpTrigger(AuthorizationLevel.Anonymous, "get", "post")] HttpRequest req,
    FunctionContext executionContext)
        {
            if (string.IsNullOrEmpty(req.Query["filter"]))
            {
                return new BadRequestObjectResult(FILTER_MESSAGE);
            }

            return BuildResult(executionContext.FunctionDefinition.PathToAssembly,
                FilterMonthDay, NormalizeDateSeparator(req.Query["filter"].ToString()));
        }

        [Function("about")]
        public IActionResult RunAbout([HttpTrigger(AuthorizationLevel.Anonymous, "get", "post")] HttpRequest req)
        {
            _logger.LogInformation("ABOUT request");
            return new OkObjectResult(Helper.GetVersion());
        }
    }

    // Raised when a year has no data file; its message is safe to show callers
    internal sealed class MissingYearDataException(int year)
        : Exception(HttpTriggerFunc.MissingYearMessage(year))
    {
        public int Year { get; } = year;
    }
}
