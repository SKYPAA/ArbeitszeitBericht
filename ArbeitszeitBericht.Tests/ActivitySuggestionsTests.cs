using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Tests;

public class ActivitySuggestionsTests
{
    private static int M(int hour, int minute) => hour * 60 + minute;

    private static Dictionary<int, long> Map(params (int Minute, long Count)[] entries) =>
        entries.ToDictionary(e => e.Minute, e => e.Count);

    /// <summary>The same number of keys in each of n consecutive minutes.</summary>
    private static void Burst(Dictionary<int, long> map, int fromMinute, int minutes, long keysPerMinute)
    {
        for (int i = 0; i < minutes; i++) map[fromMinute + i] = keysPerMinute;
    }

    [Fact]
    public void EmptyMap_GivesNoResult()
    {
        var empty = new Dictionary<int, long>();

        Assert.Null(ActivitySuggestions.FindFirstActivity(empty));
        Assert.Null(ActivitySuggestions.FindLastActivity(empty));
    }

    [Fact]
    public void StartAndEnd_AreDetected()
    {
        var map = new Dictionary<int, long>();
        Burst(map, M(7, 42), 9, 10);     // 07:42 .. 07:50, 90 keys
        Burst(map, M(12, 0), 20, 12);
        Burst(map, M(17, 4), 10, 5);     // 17:04 .. 17:13, 50 keys

        Assert.Equal(new TimeSpan(7, 42, 0), ActivitySuggestions.FindFirstActivity(map));
        Assert.Equal(new TimeSpan(17, 13, 0), ActivitySuggestions.FindLastActivity(map));
    }

    [Fact]
    public void StrayKeystrokesAt3AM_AreIgnored()
    {
        var map = new Dictionary<int, long> { [M(3, 0)] = 5, [M(3, 4)] = 4 };   // 9 keys in the window: not an activity
        Burst(map, M(8, 15), 10, 6);                                             // the real start: 08:15
        Burst(map, M(16, 40), 10, 6);                                            // the real end: 16:49
        map[M(23, 30)] = 3;                                                      // a stray key in the evening

        Assert.Equal(new TimeSpan(8, 15, 0), ActivitySuggestions.FindFirstActivity(map));
        Assert.Equal(new TimeSpan(16, 49, 0), ActivitySuggestions.FindLastActivity(map));
    }

    [Fact]
    public void OnlyStrayKeystrokes_GiveNoResult()
    {
        var map = new Dictionary<int, long> { [M(3, 0)] = 5, [M(9, 0)] = 12, [M(15, 0)] = 12 };

        Assert.Null(ActivitySuggestions.FindFirstActivity(map));
        Assert.Null(ActivitySuggestions.FindLastActivity(map));
    }

    [Fact]
    public void TheThresholdIs30KeysInTenMinutes()
    {
        var enough = Map((M(9, 0), 15), (M(9, 9), 15));    // 30 keys exactly 10 minutes apart (the window m..m+9)
        var tooFew = Map((M(9, 0), 15), (M(9, 9), 14));    // 29 keys
        var tooWide = Map((M(9, 0), 15), (M(9, 10), 15));  // 30 keys but 11 minutes apart

        Assert.Equal(new TimeSpan(9, 0, 0), ActivitySuggestions.FindFirstActivity(enough));
        Assert.Equal(new TimeSpan(9, 9, 0), ActivitySuggestions.FindLastActivity(enough));
        Assert.Null(ActivitySuggestions.FindFirstActivity(tooFew));
        Assert.Null(ActivitySuggestions.FindLastActivity(tooFew));
        // Spread over more than ten minutes the keys never fall into one window, from either side
        Assert.Null(ActivitySuggestions.FindFirstActivity(tooWide));
        Assert.Null(ActivitySuggestions.FindLastActivity(tooWide));
    }

    [Fact]
    public void ASingleMinuteWith30Keys_IsAnActivity()
    {
        var map = Map((M(10, 30), 30));

        Assert.Equal(new TimeSpan(10, 30, 0), ActivitySuggestions.FindFirstActivity(map));
        Assert.Equal(new TimeSpan(10, 30, 0), ActivitySuggestions.FindLastActivity(map));
    }

    [Fact]
    public void TheStartIsTheFirstMinuteWhoseWindowIsBusyEnough_NotTheFirstBusyMinute()
    {
        // 07:55 has a single key; it only counts once the following keys fill the window.
        var map = Map((M(7, 55), 1));
        Burst(map, M(8, 20), 10, 4);

        Assert.Equal(new TimeSpan(8, 20, 0), ActivitySuggestions.FindFirstActivity(map));

        // Keys just before a burst count towards its window: 08:17 + (08:20 .. 08:26 = 7 x 4 keys) = 2 + 28 = 30.
        map[M(8, 17)] = 2;
        Assert.Equal(new TimeSpan(8, 17, 0), ActivitySuggestions.FindFirstActivity(map));

        // ... but one key fewer is not enough, so the burst's own first minute remains the start.
        map[M(8, 17)] = 1;
        Assert.Equal(new TimeSpan(8, 20, 0), ActivitySuggestions.FindFirstActivity(map));
    }

    [Fact]
    public void ZeroCountsAreIgnored()
    {
        var map = Map((M(8, 0), 0), (M(8, 1), 0), (M(9, 0), 40), (M(18, 0), 0));

        Assert.Equal(new TimeSpan(9, 0, 0), ActivitySuggestions.FindFirstActivity(map));
        Assert.Equal(new TimeSpan(9, 0, 0), ActivitySuggestions.FindLastActivity(map));
    }

    [Fact]
    public void ActivityAtTheEndOfTheDay()
    {
        var map = Map((M(23, 59), 40));

        Assert.Equal(new TimeSpan(23, 59, 0), ActivitySuggestions.FindFirstActivity(map));
        Assert.Equal(new TimeSpan(23, 59, 0), ActivitySuggestions.FindLastActivity(map));
    }
}
