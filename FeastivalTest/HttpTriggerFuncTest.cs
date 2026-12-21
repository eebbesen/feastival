using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Moq;
using System.Reflection;
using System.Text.Json;
using Feastival.Feastival;

namespace Feastival.FeastivalTest;

public class HttpTriggerFuncTest
{
    private readonly HttpTriggerFunc _httpTriggerFunc;
    private readonly Mock<ILogger<HttpTriggerFunc>> _loggerMock;
    private readonly MethodInfo? _getJsonFilePathMethod;
    private readonly MethodInfo? _getDataMethod;
    private readonly MethodInfo? _buildResultMethod;
    private readonly Mock<FunctionContext> mockContext;
    // Feastival/data is copied into the test output folder through the project reference
    private static readonly string basePath = AppContext.BaseDirectory;
    private static readonly string expectedJson = File.ReadAllText(Path.Combine(basePath, "data", "2026.json"));

    public HttpTriggerFuncTest()
    {
        _loggerMock = new Mock<ILogger<HttpTriggerFunc>>();
        _httpTriggerFunc = CreateFunc(new DateTimeOffset(2026, 6, 15, 17, 0, 0, TimeSpan.Zero));
        _getJsonFilePathMethod = typeof(HttpTriggerFunc).GetMethod("GetJsonFilePath",
                BindingFlags.NonPublic | BindingFlags.Static, [typeof(string)]);
        _getDataMethod = typeof(HttpTriggerFunc).GetMethod("GetData",
                BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string)]);
        _buildResultMethod = typeof(HttpTriggerFunc).GetMethod("BuildResult",
                BindingFlags.NonPublic | BindingFlags.Instance);

        var mockFunctionDefinition = new Mock<FunctionDefinition>();
        mockFunctionDefinition.Setup(fd => fd.PathToAssembly).Returns(basePath);
        mockContext = new Mock<FunctionContext>();
        mockContext.Setup(fc => fc.FunctionDefinition).Returns(mockFunctionDefinition.Object);
    }

    private HttpTriggerFunc CreateFunc(DateTimeOffset utcNow) =>
        new(_loggerMock.Object, new FixedTimeProvider(utcNow));

    private Dictionary<string, List<string>> RunRangeAt(DateTimeOffset utcNow, string startDate, string endDate)
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["startDate"]).Returns(startDate);
        mockReq.Setup(req => req.Query["endDate"]).Returns(endDate);

        var result = (OkObjectResult)CreateFunc(utcNow).RunRange(mockReq.Object, mockContext.Object);

        return (Dictionary<string, List<string>>)result.Value!;
    }

    [Fact]
    public void GetJsonFilePath_ShouldReturnCorrectPathWhenNotDevelopment()
    {
        string expectedPath = Path.Combine(basePath, "data", "2026.json");

        string result = (string)_getJsonFilePathMethod!.Invoke(null, [basePath])!;

        Assert.Equal(expectedPath, result);
    }

    [Fact]
    public void GetJsonFilePath_ShouldReturnCorrectPathWhenDevelopment()
    {
        string devPath = Path.Combine("dev", "root");
        string expectedPath = Path.Combine(devPath, "data", "2026.json");
        Environment.SetEnvironmentVariable("AzureWebJobsScriptRoot", devPath);

        try
        {
            string result = (string)_getJsonFilePathMethod!.Invoke(null, [basePath])!;

            Assert.Equal(expectedPath, result);
        }
        finally
        {
            Environment.SetEnvironmentVariable("AzureWebJobsScriptRoot", null);
        }
    }

    [Fact]
    public void GetDate_ShouldReturnJsonString()
    {
        string result = (string)_getDataMethod!.Invoke(_httpTriggerFunc, [basePath])!;

        Assert.Equal(expectedJson, result);
    }

    [Fact]
    public void BuildResult_Year_ShouldReturnOkObjectResult()
    {
        var result = (IActionResult)_buildResultMethod!.Invoke(_httpTriggerFunc,
            [basePath, "", "", ""])!;
        System.Diagnostics.Debug.WriteLine($"AResult: {((OkObjectResult)result).Value}");

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("application/json", ((OkObjectResult)result).ContentTypes[0]);
        var dict = (Dictionary<string, List<string>>)((OkObjectResult)result).Value!;
        Assert.Equal(JsonSerializer.Deserialize<Dictionary<string, List<string>>>(expectedJson)!.Count,
           dict.Count);
    }

    [Fact]
    public void BuildResult_Year_ShouldReturnBadRequestObjectResult()
    {
        var result = (IActionResult)_buildResultMethod!.Invoke(_httpTriggerFunc,
            ["badpath", "", "", ""])!;

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Contains("Could not find a part of the path",
            ((BadRequestObjectResult)result).Value!.ToString());
    }

    [Fact]
    public void RunToday_ShouldReturnFullYear()
    {
        var mockReq = new Mock<HttpRequest>();

        var result = _httpTriggerFunc.RunToday(mockReq.Object, mockContext.Object);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("application/json", ((OkObjectResult)result).ContentTypes[0]);
        Assert.Equal(1, ((OkObjectResult)result).Value is Dictionary<string, List<string>> data ? data.Count : 0);
    }

    [Fact]
    public void RunYear_ShouldReturnFullYear()
    {
        var mockReq = new Mock<HttpRequest>();

        var result = _httpTriggerFunc.RunYear(mockReq.Object, mockContext.Object);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("application/json", ((OkObjectResult)result).ContentTypes[0]);
        Assert.Equal(JsonSerializer.Deserialize<Dictionary<string, List<string>>>(expectedJson),
            ((OkObjectResult)result).Value);
    }

    [Fact]
    public void RunMonthDay_ShouldReturnMessageWhenNoFilter()
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["filter"]).Returns("");

        var result = _httpTriggerFunc.RunMonthDay(mockReq.Object, mockContext.Object);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(400, ((BadRequestObjectResult)result).StatusCode);
        Assert.Equal(HttpTriggerFunc.FILTER_MESSAGE,
            ((BadRequestObjectResult)result).Value!.ToString());
    }

    [Fact]
    public void RunMonthDay_ShouldReturnEmptyWhenInvalidMonth()
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["filter"]).Returns("22");

        var result = _httpTriggerFunc.RunMonthDay(mockReq.Object, mockContext.Object);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("application/json", ((OkObjectResult)result).ContentTypes[0]);
        Assert.Equal(0,
            ((OkObjectResult)result).Value is Dictionary<string, List<string>> data ? data.Count : 0);
    }

    [Fact]
    public void RunMonthDay_ShouldReturnOnlyForDayRequested()
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["filter"]).Returns("02-15");

        var result = (OkObjectResult)_httpTriggerFunc.RunMonthDay(mockReq.Object, mockContext.Object);
        var values = (Dictionary<string, List<string>>)result.Value!;

        Assert.Equal("application/json", result.ContentTypes[0]);
        Assert.Single(values);
        Assert.Equal("National Gumdrop Day", values.First().Value[0]);
    }

    [Fact]
    public void RunMonthDay_ShouldReturnEmptyWhenInvalidDay()
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["filter"]).Returns("03-32");

        var result = _httpTriggerFunc.RunMonthDay(mockReq.Object, mockContext.Object);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("application/json", ((OkObjectResult)result).ContentTypes[0]);
        Assert.Equal(0,
            ((OkObjectResult)result).Value is Dictionary<string, List<string>> data ? data.Count : 0);
    }

    [Fact]
    public void RunAbout_ShouldReturnSha()
    {
        var mockReq = new Mock<HttpRequest>();

        var result = _httpTriggerFunc.RunAbout(mockReq.Object);

        Assert.IsType<OkObjectResult>(result);
        Assert.Matches(TestHelpers.VersionRegex(), ((OkObjectResult)result).Value!.ToString());
    }

    [Fact]
    public void RunMonthDay_ShouldReturnJustDataForRequestedMonth()
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["filter"]).Returns(("02"));

        var result = _httpTriggerFunc.RunMonthDay(mockReq.Object, mockContext.Object);

        Assert.Equal("application/json", ((OkObjectResult)result).ContentTypes[0]);
        Assert.Equal(28,
            ((OkObjectResult)result).Value is Dictionary<string, List<string>> data ? data.Count : 0);
    }

    [Fact]
    public void RunRange_ShouldReturnDataOverMonthEndIgnoreInvalidLeapDay()
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["startDate"]).Returns(("02-28"));
        mockReq.Setup(req => req.Query["endDate"]).Returns(("03-03"));

        var result = _httpTriggerFunc.RunRange(mockReq.Object, mockContext.Object);

        Assert.Equal("application/json", ((OkObjectResult)result).ContentTypes[0]);
        Assert.Equal(4,
            ((OkObjectResult)result).Value is Dictionary<string, List<string>> data ? data.Count : 0);
    }

    [Fact]
    public void RunRange_ShouldReturnErrorWithoutStartDate()
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["endDate"]).Returns(("03-03"));

        var result = _httpTriggerFunc.RunRange(mockReq.Object, mockContext.Object);

        Assert.Equal(HttpTriggerFunc.START_DATE_MESSAGE,
            ((BadRequestObjectResult)result).Value!.ToString());
    }

    [Fact]
    public void RunRange_ShouldReturnErrorWithoutStartDateOrEndDate()
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["slug"]).Returns(("03-03"));

        var result = _httpTriggerFunc.RunRange(mockReq.Object, mockContext.Object);

        Assert.Equal(HttpTriggerFunc.START_DATE_MESSAGE,
            ((BadRequestObjectResult)result).Value!.ToString());
    }

    [Fact]
    public void RunRange_ShouldReturnErrorWithoutEndDate()
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["startDate"]).Returns(("02-28"));

        var result = _httpTriggerFunc.RunRange(mockReq.Object, mockContext.Object);

        Assert.Equal(HttpTriggerFunc.END_DATE_MESSAGE,
            ((BadRequestObjectResult)result).Value!.ToString());
    }

    [Fact]
    public void RunMonthDay_ShouldAcceptSlashSeparator()
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["filter"]).Returns("02/15");

        var result = (OkObjectResult)_httpTriggerFunc.RunMonthDay(mockReq.Object, mockContext.Object);
        var values = (Dictionary<string, List<string>>)result.Value!;

        Assert.Equal("application/json", result.ContentTypes[0]);
        Assert.Single(values);
        Assert.Equal("National Gumdrop Day", values.First().Value[0]);
    }

    [Fact]
    public void RunRange_ShouldAcceptSlashSeparators()
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["startDate"]).Returns("02/28");
        mockReq.Setup(req => req.Query["endDate"]).Returns("03/03");

        var result = _httpTriggerFunc.RunRange(mockReq.Object, mockContext.Object);

        Assert.Equal("application/json", ((OkObjectResult)result).ContentTypes[0]);
        Assert.Equal(4,
            ((OkObjectResult)result).Value is Dictionary<string, List<string>> data ? data.Count : 0);
    }

    [Fact]
    public void RunRange_ShouldReturnErrorWithInvalidStartDate()
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["startDate"]).Returns(("02-31"));

        var result = _httpTriggerFunc.RunRange(mockReq.Object, mockContext.Object);

        Assert.Equal(HttpTriggerFunc.END_DATE_MESSAGE,
            ((BadRequestObjectResult)result).Value!.ToString());
    }

    [Fact]
    public void RunRange_ShouldWrapIntoNextYearWhenEndDateIsBeforeStartDate()
    {
        // 2025-12-30 in Central time; both 2025 and 2026 data files exist
        var data = RunRangeAt(new DateTimeOffset(2025, 12, 30, 18, 0, 0, TimeSpan.Zero), "12-30", "01-01");

        Assert.Equal(["2025-12-30", "2025-12-31", "2026-01-01"], data.Keys);
        Assert.NotEmpty(data["2026-01-01"]);
    }

    [Fact]
    public void RunRange_ShouldNotDuplicateDaysWhenLoadingTwoYears()
    {
        var data = RunRangeAt(new DateTimeOffset(2025, 12, 30, 18, 0, 0, TimeSpan.Zero), "12-31", "01-01");
        var expected2026 = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(expectedJson)!;

        Assert.Equal([.. expected2026["2026-01-01"].OrderBy(v => v)], data["2026-01-01"]);
    }

    [Fact]
    public void RunRange_ShouldReturnEmptyDaysWhenNextYearHasNoData()
    {
        // The newest data file has no file for the year after it, so those days come back empty
        int lastYear = Directory.GetFiles(Path.Combine(basePath, "data"), "*.json")
            .Select(file => int.Parse(Path.GetFileNameWithoutExtension(file), CultureInfo.InvariantCulture))
            .Max();
        int nextYear = lastYear + 1;
        var data = RunRangeAt(new DateTimeOffset(lastYear, 12, 30, 18, 0, 0, TimeSpan.Zero), "12-30", "01-02");

        Assert.Equal([$"{lastYear}-12-30", $"{lastYear}-12-31", $"{nextYear}-01-01", $"{nextYear}-01-02"], data.Keys);
        Assert.NotEmpty(data[$"{lastYear}-12-30"]);
        Assert.Empty(data[$"{nextYear}-01-01"]);
        Assert.Empty(data[$"{nextYear}-01-02"]);
    }

    [Fact]
    public void RunRange_ShouldUseCentralTimeYear()
    {
        // 2026-01-01 03:00 UTC is still 2025-12-31 in Central time
        var data = RunRangeAt(new DateTimeOffset(2026, 1, 1, 3, 0, 0, TimeSpan.Zero), "12-31", "01-01");

        Assert.Equal(["2025-12-31", "2026-01-01"], data.Keys);
    }

    [Fact]
    public void RunRange_ShouldReturnSameYearRangeUnchanged()
    {
        var data = RunRangeAt(new DateTimeOffset(2026, 6, 15, 17, 0, 0, TimeSpan.Zero), "04-15", "04-16");

        Assert.Equal(["2026-04-15", "2026-04-16"], data.Keys);
    }

    [Fact]
    public void RunRange_ShouldReturnErrorWhenRangeIsTooLong()
    {
        // 02-29 doesn't exist in 2027, so the end date lands on 2028-02-29: 416 days
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["startDate"]).Returns("01-10");
        mockReq.Setup(req => req.Query["endDate"]).Returns("02-29");

        var result = CreateFunc(new DateTimeOffset(2027, 6, 1, 17, 0, 0, TimeSpan.Zero))
            .RunRange(mockReq.Object, mockContext.Object);

        Assert.Equal(400, ((BadRequestObjectResult)result).StatusCode);
        Assert.Equal(Helper.RANGE_TOO_LONG_MESSAGE, ((BadRequestObjectResult)result).Value!.ToString());
    }

    [Fact]
    public void RunRange_ShouldReturnStartDateMessageWhenStartDateIsInvalid()
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["startDate"]).Returns("02-31");
        mockReq.Setup(req => req.Query["endDate"]).Returns("03-03");

        var result = _httpTriggerFunc.RunRange(mockReq.Object, mockContext.Object);

        Assert.Equal(HttpTriggerFunc.START_DATE_MESSAGE, ((BadRequestObjectResult)result).Value!.ToString());
    }

    [Fact]
    public void RunRange_ShouldReturnEndDateMessageWhenEndDateIsInvalid()
    {
        var mockReq = new Mock<HttpRequest>();
        mockReq.Setup(req => req.Query["startDate"]).Returns("02-28");
        mockReq.Setup(req => req.Query["endDate"]).Returns("13-01");

        var result = _httpTriggerFunc.RunRange(mockReq.Object, mockContext.Object);

        Assert.Equal(HttpTriggerFunc.END_DATE_MESSAGE, ((BadRequestObjectResult)result).Value!.ToString());
    }

    [Fact]
    public void BuildResult_Range_ShouldReturnBadRequestWhenStartYearHasNoData()
    {
        var result = (IActionResult)_buildResultMethod!.Invoke(_httpTriggerFunc,
            [basePath, "RANGE", "2030-01-01", "2030-01-02"])!;

        Assert.IsType<BadRequestObjectResult>(result);
    }
}
