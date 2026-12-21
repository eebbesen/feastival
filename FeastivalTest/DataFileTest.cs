using System.Globalization;
using System.Text.Json;

namespace Feastival.FeastivalTest;

// Checks the production data files in Feastival/data, not the test copies in FeastivalTest/data
public class DataFileTest
{
    private static readonly string dataPath =
        Path.Combine("..", "..", "..", "..", "Feastival", "data");

    private static Dictionary<string, List<string>> Load(int year)
    {
        string json = File.ReadAllText(Path.Combine(dataPath, $"{year}.json"));
        return JsonSerializer.Deserialize<Dictionary<string, List<string>>>(json)!;
    }

    private static DateOnly NthWeekday(int year, int month, DayOfWeek day, int n)
    {
        var first = new DateOnly(year, month, 1);
        int offset = ((int)day - (int)first.DayOfWeek + 7) % 7;
        return first.AddDays(offset + (7 * (n - 1)));
    }

    private static DateOnly LastWeekday(int year, int month, DayOfWeek day)
    {
        var last = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        int offset = ((int)last.DayOfWeek - (int)day + 7) % 7;
        return last.AddDays(-offset);
    }

    [Theory]
    [InlineData(2025)]
    [InlineData(2026)]
    [InlineData(2027)]
    public void DataFile_HasEveryDateOfTheYearInOrder(int year)
    {
        var data = Load(year);
        var expected = Enumerable
            .Range(0, DateTime.IsLeapYear(year) ? 366 : 365)
            .Select(i => new DateOnly(year, 1, 1).AddDays(i).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
            .ToList();

        Assert.Equal(expected, data.Keys.ToList());
    }

    [Fact]
    public void DataFile2027_HasSameHolidaysAs2026()
    {
        static List<string> AllNames(Dictionary<string, List<string>> data) =>
            data.Values.SelectMany(names => names).Order(StringComparer.Ordinal).ToList();

        Assert.Equal(AllNames(Load(2026)), AllNames(Load(2027)));
    }

    private static IEnumerable<(string Holiday, DateOnly Date)> ShiftingDays(int year) =>
    [
        ("National Fruitcake Toss Day", NthWeekday(year, 1, DayOfWeek.Saturday, 1)),
        ("National Chili Day", NthWeekday(year, 2, DayOfWeek.Thursday, 4)),
        ("National Pancake Day (IHOP)", NthWeekday(year, 3, DayOfWeek.Tuesday, 1)),
        ("National Burrito Day", NthWeekday(year, 4, DayOfWeek.Thursday, 1)),
        ("National Pizza Party Day", NthWeekday(year, 5, DayOfWeek.Friday, 3)),
        ("National French Fry Day", NthWeekday(year, 7, DayOfWeek.Friday, 2)),
        ("World Kebab Day", NthWeekday(year, 7, DayOfWeek.Friday, 2)),
        ("National Hot Dog Day", NthWeekday(year, 7, DayOfWeek.Wednesday, 3)),
        ("National Ice Cream Day", NthWeekday(year, 7, DayOfWeek.Sunday, 3)),
        ("National Refreshment Day", NthWeekday(year, 7, DayOfWeek.Thursday, 4)),
        ("National Chili Dog Day", LastWeekday(year, 7, DayOfWeek.Thursday)),
        ("National IPA Day", NthWeekday(year, 8, DayOfWeek.Thursday, 1)),
        ("National Taco Day", NthWeekday(year, 10, DayOfWeek.Tuesday, 1)),
    ];

    public static TheoryData<int, string, DateOnly> ShiftingDayCases()
    {
        var cases = new TheoryData<int, string, DateOnly>();
        foreach (int year in new[] { 2026, 2027 })
        {
            foreach (var (holiday, date) in ShiftingDays(year))
            {
                cases.Add(year, holiday, date);
            }
        }
        // Officially only on Feb 29; the last day of February is used in other years
        cases.Add(2026, "Surf & Turf Day", new DateOnly(2026, 2, 28));
        cases.Add(2027, "Surf & Turf Day", new DateOnly(2027, 2, 28));
        return cases;
    }

    [Theory]
    [MemberData(nameof(ShiftingDayCases))]
    public void DataFile_ShiftingDaysFallOnTheirRuleDate(int year, string holiday, DateOnly expected)
    {
        var dates = Load(year)
            .Where(entry => entry.Value.Contains(holiday))
            .Select(entry => entry.Key)
            .ToList();

        Assert.Equal([expected.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)], dates);
    }

    [Theory]
    [InlineData(2025)]
    [InlineData(2026)]
    [InlineData(2027)]
    public void DataFile_JuneDoughnutDayIsFirstFridayOfJune(int year)
    {
        // National Doughnut Day is also on Nov 5, so only check June
        var juneDates = Load(year)
            .Where(entry => entry.Key.StartsWith($"{year}-06-", StringComparison.Ordinal)
                && entry.Value.Contains("National Doughnut Day"))
            .Select(entry => entry.Key)
            .ToList();
        string expected = NthWeekday(year, 6, DayOfWeek.Friday, 1)
            .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        Assert.Equal([expected], juneDates);
    }

    [Fact]
    public void NthWeekday_And_LastWeekday_MatchKnownDates()
    {
        // July 2027 starts on a Thursday
        Assert.Equal(new DateOnly(2027, 7, 1), NthWeekday(2027, 7, DayOfWeek.Thursday, 1));
        Assert.Equal(new DateOnly(2027, 7, 21), NthWeekday(2027, 7, DayOfWeek.Wednesday, 3));
        Assert.Equal(new DateOnly(2027, 7, 29), LastWeekday(2027, 7, DayOfWeek.Thursday));
        Assert.Equal(new DateOnly(2027, 7, 31), LastWeekday(2027, 7, DayOfWeek.Saturday));
    }
}
