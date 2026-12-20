using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Feastival.Feastival
{
    public static partial class Helper
    {

        [GeneratedRegex(@"^[^-]*-(.*)")]
        private static partial Regex MyRegex();
        private static readonly Regex PATTERN = MyRegex();
        private const string ISO_DATE_FORMAT = "yyyy-MM-dd";
        public const int MAX_RANGE_DAYS = 366;
        public static readonly string RANGE_TOO_LONG_MESSAGE =
            $"Date ranges can cover at most {MAX_RANGE_DAYS} days (one full year, including leap years). "
            + "Please request a shorter range, or split it into several requests.";
        public static readonly string RANGE_ORDER_MESSAGE =
            "The endDate must be on or after the startDate.";

        public static Dictionary<string, List<string>> Filter(Dictionary<string, List<string>> data,
            string filter)
        {
            return data.Where(kvp => PATTERN.Match(kvp.Key).Groups[1].ToString().StartsWith(filter))
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value.OrderBy(v => v).ToList());
        }

        public static Dictionary<string, List<string>> FilterRange(Dictionary<string, List<string>> data,
            string startDate, string endDate)
        {
            Dictionary<string, List<string>> result = [];
            DateTime sd = DateTime.ParseExact(startDate, ISO_DATE_FORMAT, CultureInfo.InvariantCulture);
            DateTime ed = DateTime.ParseExact(endDate, ISO_DATE_FORMAT, CultureInfo.InvariantCulture);

            ValidateRange(sd, ed);

            // Match on the full date so data from more than one year can't produce duplicates.
            // A day with no data (such as a year whose file doesn't exist yet) is empty.
            for (DateTime date = sd; date <= ed; date = date.AddDays(1))
            {
                var key = date.ToString(ISO_DATE_FORMAT, CultureInfo.InvariantCulture);
                result.Add(key, data.TryGetValue(key, out var names) ? [.. names.OrderBy(v => v)] : []);
            }

            return result;
        }

        // Throws ArgumentException with a caller-friendly message when the range is backwards or too long
        public static void ValidateRange(DateTime startDate, DateTime endDate)
        {
            if (endDate < startDate)
            {
                throw new ArgumentException(RANGE_ORDER_MESSAGE);
            }

            if ((endDate - startDate).Days + 1 > MAX_RANGE_DAYS)
            {
                throw new ArgumentException(RANGE_TOO_LONG_MESSAGE);
            }
        }

        public static string GetVersion()
        {
            var attribute = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            return attribute?.InformationalVersion ?? string.Empty;
        }
    }
}
