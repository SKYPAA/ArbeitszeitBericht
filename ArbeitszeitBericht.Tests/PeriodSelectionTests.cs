using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;

namespace ArbeitszeitBericht.Tests;

/// <summary>The arithmetic behind the calendar period selection (PeriodSelection): kinds are inferred from the dates.</summary>
public class PeriodSelectionTests
{
    private static DateTime D(string iso) => DateTime.Parse(iso, System.Globalization.CultureInfo.InvariantCulture);

    // 2026-11-27 is a Friday; 2026-11-23 is the Monday of that week.

    [Theory]
    [InlineData("2026-11-27", "2026-11-27", PeriodKind.Day)]
    [InlineData("2026-11-23", "2026-11-29", PeriodKind.Week)]
    [InlineData("2026-11-23", "2026-11-28", PeriodKind.Custom)]   // Monday to Saturday is no week
    [InlineData("2026-11-24", "2026-11-30", PeriodKind.Custom)]   // seven days, but not from a Monday
    [InlineData("2026-11-01", "2026-11-30", PeriodKind.Month)]
    [InlineData("2028-02-01", "2028-02-29", PeriodKind.Month)]    // leap February
    [InlineData("2026-11-02", "2026-11-30", PeriodKind.Custom)]
    [InlineData("2026-11-20", "2026-12-19", PeriodKind.Custom)]   // the eEvo month is just a range here
    [InlineData("2026-01-01", "2026-12-31", PeriodKind.Year)]
    [InlineData("2026-01-01", "2026-12-30", PeriodKind.Custom)]
    public void Infer_RecognizesWholePeriods(string from, string to, PeriodKind expected)
    {
        Assert.Equal(expected, PeriodSelection.Infer(D(from), D(to)));
    }

    [Fact]
    public void Infer_ReversedDatesAreOrdered()
    {
        Assert.Equal(PeriodKind.Week, PeriodSelection.Infer(D("2026-11-29"), D("2026-11-23")));
    }

    [Fact]
    public void WeekContaining_RunsMondayToSunday()
    {
        Assert.Equal((D("2026-11-23"), D("2026-11-29")), PeriodSelection.WeekContaining(D("2026-11-29"))); // a Sunday
        Assert.Equal((D("2026-11-23"), D("2026-11-29")), PeriodSelection.WeekContaining(D("2026-11-23"))); // the Monday
        Assert.Equal((D("2026-11-23"), D("2026-11-29")), PeriodSelection.WeekContaining(D("2026-11-27")));
    }

    [Fact]
    public void MonthAndYearContaining()
    {
        Assert.Equal((D("2028-02-01"), D("2028-02-29")), PeriodSelection.MonthContaining(D("2028-02-14")));
        Assert.Equal((D("2026-01-01"), D("2026-12-31")), PeriodSelection.YearContaining(D("2026-07-04")));
    }

    [Fact]
    public void Step_Day_SkipsDaysWithoutTargetHours()
    {
        var config = new TargetHoursConfig(); // Saturday and Sunday are 0

        // Friday -> next: the weekend is skipped, Monday it is.
        Assert.Equal((D("2026-11-30"), D("2026-11-30")), PeriodSelection.Step(D("2026-11-27"), D("2026-11-27"), 1, config));
        // Monday -> previous: Friday.
        Assert.Equal((D("2026-11-27"), D("2026-11-27")), PeriodSelection.Step(D("2026-11-30"), D("2026-11-30"), -1, config));
    }

    [Fact]
    public void Step_Day_WithoutConfigIsTheNextCalendarDay()
    {
        Assert.Equal((D("2026-11-28"), D("2026-11-28")), PeriodSelection.Step(D("2026-11-27"), D("2026-11-27"), 1));
    }

    [Fact]
    public void Step_Day_SkipsAPublicHoliday()
    {
        // 2026-12-25 (Friday) is Christmas in Nordrhein-Westfalen, the 24th a normal working day.
        var config = new TargetHoursConfig { HolidayRegion = "DE-NW" };
        Assert.Equal((D("2026-12-28"), D("2026-12-28")), PeriodSelection.Step(D("2026-12-24"), D("2026-12-24"), 1, config));
    }

    [Fact]
    public void Step_Week_MovesBySevenDays()
    {
        Assert.Equal((D("2026-11-30"), D("2026-12-06")), PeriodSelection.Step(D("2026-11-23"), D("2026-11-29"), 1));
        Assert.Equal((D("2026-11-16"), D("2026-11-22")), PeriodSelection.Step(D("2026-11-23"), D("2026-11-29"), -1));
    }

    [Fact]
    public void Step_Month_MovesToTheWholeNextAndPreviousMonth()
    {
        Assert.Equal((D("2026-12-01"), D("2026-12-31")), PeriodSelection.Step(D("2026-11-01"), D("2026-11-30"), 1));
        Assert.Equal((D("2026-02-01"), D("2026-02-28")), PeriodSelection.Step(D("2026-03-01"), D("2026-03-31"), -1));
        Assert.Equal((D("2025-12-01"), D("2025-12-31")), PeriodSelection.Step(D("2026-01-01"), D("2026-01-31"), -1));
        Assert.Equal((D("2028-02-01"), D("2028-02-29")), PeriodSelection.Step(D("2028-01-01"), D("2028-01-31"), 1));
    }

    [Fact]
    public void Step_Year_MovesByOneYear()
    {
        Assert.Equal((D("2027-01-01"), D("2027-12-31")), PeriodSelection.Step(D("2026-01-01"), D("2026-12-31"), 1));
        Assert.Equal((D("2025-01-01"), D("2025-12-31")), PeriodSelection.Step(D("2026-01-01"), D("2026-12-31"), -1));
    }

    [Fact]
    public void Step_CustomRange_MovesByItsOwnLength()
    {
        // 10th to 14th = 5 days
        Assert.Equal((D("2026-11-15"), D("2026-11-19")), PeriodSelection.Step(D("2026-11-10"), D("2026-11-14"), 1));
        Assert.Equal((D("2026-11-05"), D("2026-11-09")), PeriodSelection.Step(D("2026-11-10"), D("2026-11-14"), -1));
    }

    [Fact]
    public void ContainingToday_KeepsTheKind()
    {
        DateTime today = D("2026-11-27");
        Assert.Equal((today, today), PeriodSelection.ContainingToday(D("2026-03-03"), D("2026-03-03"), today));
        Assert.Equal((D("2026-11-23"), D("2026-11-29")), PeriodSelection.ContainingToday(D("2026-03-02"), D("2026-03-08"), today));
        Assert.Equal((D("2026-11-01"), D("2026-11-30")), PeriodSelection.ContainingToday(D("2026-03-01"), D("2026-03-31"), today));
        Assert.Equal((D("2026-01-01"), D("2026-12-31")), PeriodSelection.ContainingToday(D("2025-01-01"), D("2025-12-31"), today));
    }

    [Fact]
    public void ContainingToday_CustomRangeBecomesToday()
    {
        DateTime today = D("2026-11-27");
        Assert.Equal((today, today), PeriodSelection.ContainingToday(D("2026-03-03"), D("2026-03-20"), today));
    }

    [Fact]
    public void Title_ForEachKind()
    {
        Assert.StartsWith("27.11.2026", PeriodSelection.Title(D("2026-11-27"), D("2026-11-27")));
        Assert.Equal("2026 KW 48", PeriodSelection.Title(D("2026-11-23"), D("2026-11-29")));
        Assert.EndsWith("2026", PeriodSelection.Title(D("2026-11-01"), D("2026-11-30")));
        Assert.Equal("Jahr 2026", PeriodSelection.Title(D("2026-01-01"), D("2026-12-31")));
        Assert.Equal("20.11.2026\n19.12.2026", PeriodSelection.Title(D("2026-11-20"), D("2026-12-19")));
    }

    [Fact]
    public void Title_Week_UsesTheIsoYear()
    {
        // The week of 30.12.2024 is ISO week 1 of 2025.
        Assert.Equal("2025 KW 1", PeriodSelection.Title(D("2024-12-30"), D("2025-01-05")));
    }

    [Theory]
    [InlineData("Calendar", PeriodSelectionMode.Calendar)]
    [InlineData("calendar", PeriodSelectionMode.Calendar)]
    [InlineData("Buttons", PeriodSelectionMode.Buttons)]
    [InlineData("", PeriodSelectionMode.Buttons)]
    [InlineData(null, PeriodSelectionMode.Buttons)]
    [InlineData("nonsense", PeriodSelectionMode.Buttons)]
    public void ParseMode_FallsBackToButtons(string? text, PeriodSelectionMode expected)
    {
        Assert.Equal(expected, PeriodSelection.ParseMode(text));
    }
}
