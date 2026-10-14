using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Tests;

public class TimeRoundingTests
{
    private static TimeSpan T(string text) => TimeSpan.Parse(text);

    [Theory]
    // Nearest: kaufmännisch, a tie (exactly half a step) rounds up
    [InlineData("08:07", 5, RoundingMode.Nearest, "08:05")]
    [InlineData("08:08", 5, RoundingMode.Nearest, "08:10")]
    [InlineData("08:05", 10, RoundingMode.Nearest, "08:10")]    // tie
    [InlineData("08:04", 10, RoundingMode.Nearest, "08:00")]
    [InlineData("08:07", 15, RoundingMode.Nearest, "08:00")]
    [InlineData("08:08", 15, RoundingMode.Nearest, "08:15")]
    [InlineData("08:14", 30, RoundingMode.Nearest, "08:00")]
    [InlineData("08:15", 30, RoundingMode.Nearest, "08:30")]    // tie
    [InlineData("08:44", 30, RoundingMode.Nearest, "08:30")]
    [InlineData("08:45", 30, RoundingMode.Nearest, "09:00")]    // tie, rolls into the next hour
    // Down
    [InlineData("08:59", 15, RoundingMode.Down, "08:45")]
    [InlineData("08:45", 15, RoundingMode.Down, "08:45")]       // already on the grid
    [InlineData("08:00", 30, RoundingMode.Down, "08:00")]
    [InlineData("08:29", 30, RoundingMode.Down, "08:00")]
    [InlineData("08:04", 5, RoundingMode.Down, "08:00")]
    [InlineData("08:09", 10, RoundingMode.Down, "08:00")]
    // Up
    [InlineData("08:01", 15, RoundingMode.Up, "08:15")]
    [InlineData("08:15", 15, RoundingMode.Up, "08:15")]         // already on the grid
    [InlineData("08:00", 30, RoundingMode.Up, "08:00")]
    [InlineData("08:31", 30, RoundingMode.Up, "09:00")]
    [InlineData("08:56", 5, RoundingMode.Up, "09:00")]
    [InlineData("08:11", 10, RoundingMode.Up, "08:20")]
    // None
    [InlineData("08:07", 5, RoundingMode.None, "08:07")]
    [InlineData("08:07", 30, RoundingMode.None, "08:07")]
    // A step of 1 (or less) keeps the minute in every mode
    [InlineData("08:07", 1, RoundingMode.Up, "08:07")]
    [InlineData("08:07", 0, RoundingMode.Down, "08:07")]
    public void Round(string time, int step, RoundingMode mode, string expected) =>
        Assert.Equal(T(expected), TimeRounding.Round(T(time), step, mode));

    [Theory]
    [InlineData("08:02:59", 5, RoundingMode.Nearest, "08:00")]   // seconds are dropped first: 08:02, not 08:03
    [InlineData("08:02:59", 5, RoundingMode.Up, "08:05")]
    [InlineData("08:05:59", 5, RoundingMode.Up, "08:05")]        // 08:05 is on the grid once the seconds are gone
    [InlineData("08:04:59", 5, RoundingMode.Down, "08:00")]
    [InlineData("08:07:45", 5, RoundingMode.None, "08:07")]
    [InlineData("08:07:45.500", 1, RoundingMode.Nearest, "08:07")]
    public void Round_DropsTheSecondsFirst(string time, int step, RoundingMode mode, string expected) =>
        Assert.Equal(T(expected), TimeRounding.Round(T(time), step, mode));

    [Theory]
    [InlineData("23:58", 5, RoundingMode.Up)]
    [InlineData("23:58", 5, RoundingMode.Nearest)]
    [InlineData("23:58", 15, RoundingMode.Up)]
    [InlineData("23:58", 30, RoundingMode.Nearest)]
    [InlineData("23:59", 5, RoundingMode.Nearest)]
    [InlineData("23:59", 10, RoundingMode.Up)]
    [InlineData("23:59:59", 5, RoundingMode.Up)]
    public void Round_NeverWrapsPastMidnight(string time, int step, RoundingMode mode) =>
        Assert.Equal(T("23:59"), TimeRounding.Round(T(time), step, mode));

    [Theory]
    [InlineData("23:58", 5, RoundingMode.Down, "23:55")]
    [InlineData("23:59", 30, RoundingMode.Down, "23:30")]
    [InlineData("23:59", 5, RoundingMode.None, "23:59")]
    [InlineData("23:52", 5, RoundingMode.Nearest, "23:50")]
    [InlineData("23:53", 5, RoundingMode.Nearest, "23:55")]
    public void Round_LateInTheDay(string time, int step, RoundingMode mode, string expected) =>
        Assert.Equal(T(expected), TimeRounding.Round(T(time), step, mode));

    [Theory]
    [InlineData(RoundingMode.None)]
    [InlineData(RoundingMode.Nearest)]
    [InlineData(RoundingMode.Down)]
    [InlineData(RoundingMode.Up)]
    public void Round_Midnight_StaysMidnight(RoundingMode mode) =>
        Assert.Equal(TimeSpan.Zero, TimeRounding.Round(TimeSpan.Zero, 15, mode));

    [Fact]
    public void Round_EveryMinuteOfTheDay_EveryStep_EveryMode()
    {
        foreach (int step in new[] { 5, 10, 15, 30 })
        {
            for (int minute = 0; minute < 24 * 60; minute++)
            {
                var time = TimeSpan.FromMinutes(minute);

                int none = (int)TimeRounding.Round(time, step, RoundingMode.None).TotalMinutes;
                int down = (int)TimeRounding.Round(time, step, RoundingMode.Down).TotalMinutes;
                int up = (int)TimeRounding.Round(time, step, RoundingMode.Up).TotalMinutes;
                int nearest = (int)TimeRounding.Round(time, step, RoundingMode.Nearest).TotalMinutes;
                string at = $"{time:hh\\:mm} step {step}";

                Assert.True(none == minute, at);

                Assert.True(down <= minute && minute - down < step && down % step == 0, at);

                // Up reaches the next grid point, except that the last grid point past 23:59 is capped
                Assert.True(up >= minute && up - minute < step && (up % step == 0 || up == TimeRounding.LastMinuteOfDay), at);

                // Nearest is the closer neighbor, a tie goes up; near midnight it is capped
                int downDistance = minute - down;
                int upGrid = down % step == 0 && downDistance == 0 ? down : down + step;
                int expectedNearest = downDistance * 2 >= step && downDistance != 0 ? upGrid : down;
                Assert.True(nearest == Math.Min(expectedNearest, TimeRounding.LastMinuteOfDay), $"{at}: {nearest} vs {expectedNearest}");

                Assert.InRange(nearest, 0, TimeRounding.LastMinuteOfDay);
                Assert.InRange(up, 0, TimeRounding.LastMinuteOfDay);
            }
        }
    }

    [Theory]
    [InlineData("Nearest", RoundingMode.Nearest)]
    [InlineData("None", RoundingMode.None)]
    [InlineData("down", RoundingMode.Down)]
    [InlineData("UP", RoundingMode.Up)]
    [InlineData(null, RoundingMode.Nearest)]
    [InlineData("", RoundingMode.Nearest)]
    [InlineData("garbage", RoundingMode.Nearest)]
    [InlineData("7", RoundingMode.Nearest)]
    public void ParseMode(string? text, RoundingMode expected) =>
        Assert.Equal(expected, TimeRounding.ParseMode(text));
}
