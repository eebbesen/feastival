using Feastival.Feastival;
using System.Text.Json;

namespace Feastival.FeastivalTest;

public class HelperTest
{
    // Feastival/data is copied into the test output folder through the project reference
    private static readonly string basePath = AppContext.BaseDirectory;
    private static readonly string json =
        File.ReadAllText(Path.Combine(basePath, "data", "2025.json"));
    private static readonly Dictionary<string, List<string>> data =
        JsonSerializer.Deserialize<Dictionary<string, List<string>>>(json)!;

    [Fact]
    public void GetVersion()
    {
        string version = Helper.GetVersion();

        Assert.True(TestHelpers.VersionRegex().Match(version).Success,
            $"Version '{version}' could not be parsed into parts");
    }

    [Theory]
    [InlineData("1.1.0+4ef1a12c0a5f7c6d1b2e3f4a5b6c7d8e9f0a1b2c")]
    [InlineData("1.1.1-alpha.0.3+4ef1a12c0a5f7c6d1b2e3f4a5b6c7d8e9f0a1b2c")]
    [InlineData("2.0.0-rc.1+4ef1a12c0a5f7c6d1b2e3f4a5b6c7d8e9f0a1b2c")]
    public void VersionRegex_ShouldAcceptMinVerVersions(string version)
    {
        Assert.Matches(TestHelpers.VersionRegex(), version);
    }

    [Theory]
    [InlineData("1.1+4ef1a12c0a5f7c6d1b2e3f4a5b6c7d8e9f0a1b2c")]
    [InlineData("1.1.0")]
    [InlineData("1.1.0-+4ef1a12c0a5f7c6d1b2e3f4a5b6c7d8e9f0a1b2c")]
    public void VersionRegex_ShouldRejectMalformedVersions(string version)
    {
        Assert.DoesNotMatch(TestHelpers.VersionRegex(), version);
    }

    [Fact]
    public void FilterMultiple_WithEndDateDifferentFromStartDate_ShouldReturnAllData()
    {
        var result = Helper.FilterRange(data, "2025-04-15", "2025-04-16");
        Assert.Equal(2, result.Count);
        Assert.Equal(["McDonald's Day", "National Glazed Spiral Ham Day"], result.Values.First());
        Assert.Equal(["Day of the Mushroom", "National Eggs Benedict Day"], result.Values.Last());
    }

    [Fact]
    public void FilterMultiple_WithEndDateDifferentFromStartDateAcrossMonth_ShouldReturnAllData()
    {
        var result = Helper.FilterRange(data, "2025-04-29", "2025-05-02");
        Assert.Equal(4, result.Count);
        Assert.Equal(["National Shrimp Scampi Day"], result.Values.First());
        Assert.Equal(["National Truffles Day", "School Lunch Hero Day"], result.Values.Last());
    }

    [Fact]
    public void FilterRange_AcrossNewYear_ShouldReturnEmptyDaysForMissingYear()
    {
        var result = Helper.FilterRange(data, "2025-12-31", "2026-01-01");

        Assert.Equal(["2025-12-31", "2026-01-01"], result.Keys);
        Assert.NotEmpty(result["2025-12-31"]);
        Assert.Empty(result["2026-01-01"]);
    }

    [Fact]
    public void FilterRange_ShouldMatchOnFullDateNotJustMonthAndDay()
    {
        var twoYears = new Dictionary<string, List<string>>
        {
            ["2025-01-01"] = ["Old Day"],
            ["2026-01-01"] = ["New Day B", "New Day A"]
        };

        var result = Helper.FilterRange(twoYears, "2026-01-01", "2026-01-01");

        Assert.Equal(["New Day A", "New Day B"], result["2026-01-01"]);
    }

    [Fact]
    public void FilterRange_ShouldAllowExactly366Days()
    {
        var result = Helper.FilterRange(data, "2028-01-01", "2028-12-31");

        Assert.Equal(Helper.MAX_RANGE_DAYS, result.Count);
    }

    [Fact]
    public void FilterRange_ShouldRejectRangesOver366Days()
    {
        var ex = Assert.Throws<ArgumentException>(() => Helper.FilterRange(data, "2025-01-01", "2026-01-02"));

        Assert.Equal(Helper.RANGE_TOO_LONG_MESSAGE, ex.Message);
    }

    [Fact]
    public void FilterRange_ShouldRejectEndDateBeforeStartDate()
    {
        var ex = Assert.Throws<ArgumentException>(() => Helper.FilterRange(data, "2025-12-30", "2025-01-01"));

        Assert.Equal(Helper.RANGE_ORDER_MESSAGE, ex.Message);
    }

    [Fact]
    public void Filter_ShouldReturnAllDataForMonth()
    {
        Assert.Equal(DateTime.DaysInMonth(2025, 2), Helper.Filter(data, "02").Count);
    }

    [Fact]
    public void Filter_ShouldReturnEmptyForInvalidMonth()
    {
        Assert.Empty(Helper.Filter(data, "9999"));
    }

    [Fact]
    public void Filter_ShouldReturnAllDataForDay()
    {
        var result = Helper.Filter(data, "04-15");
        Assert.Single(result);
        Assert.Equal(["McDonald's Day", "National Glazed Spiral Ham Day"], result.Values.First());
    }

    [Fact]
    public void Filter_ShouldSortData()
    {
        var result = Helper.Filter(data, "02-22");
        Assert.Single(result);
        Assert.Equal(["National Cook a Sweet Potato Day", "National Margarita Day"], result.Values.First());
    }

    [Fact]
    public void Filter_ShouldReturnEmptyForInvalidDay()
    {
        Assert.Empty(Helper.Filter(data, "05-9"));
    }

    [Fact]
    public void Filter_ShouldReturnValuesWhenOnlyFirstDigitOfDayProvided()
    {
        Assert.Equal(9, Helper.Filter(data, "05-0").Count);
    }
}
