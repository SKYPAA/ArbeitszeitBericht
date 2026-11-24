namespace ArbeitszeitBericht.Helpers
{
  /// <summary>How the Visuell distribution card picks the projects it draws on their own.</summary>
  public enum DistributionLimitMode
  {
    /// <summary>The N largest projects.</summary>
    Count,
    /// <summary>Every project at or above a threshold (hours or percent of the total).</summary>
    Threshold
  }

  public enum DistributionThresholdUnit
  {
    Hours,
    Percent
  }

  /// <summary>
  /// The user's choice (Einstellungen > Leistung > "Projekt-Verteilung"), settings <c>DistributionLimitMode</c>,
  /// <c>DistributionMaxProjects</c>, <c>DistributionThreshold</c>, <c>DistributionThresholdUnit</c>.
  /// </summary>
  public readonly record struct DistributionLimit(DistributionLimitMode Mode, int MaxProjects, double Threshold, DistributionThresholdUnit Unit)
  {
    public const int MinProjects = 1;
    public const int MaxProjectsLimit = 200;

    public static DistributionLimit Default => new(DistributionLimitMode.Count, 10, 5, DistributionThresholdUnit.Percent);

    /// <summary>Parses the stored values; anything unknown or out of range falls back to the default / is clamped.</summary>
    public static DistributionLimit FromSettings(string? mode, int maxProjects, double threshold, string? unit)
    {
      var d = Default;
      return new DistributionLimit(
        Enum.TryParse(mode, true, out DistributionLimitMode m) && Enum.IsDefined(m) ? m : d.Mode,
        Math.Clamp(maxProjects, MinProjects, MaxProjectsLimit),
        double.IsFinite(threshold) && threshold >= 0 ? threshold : d.Threshold,
        Enum.TryParse(unit, true, out DistributionThresholdUnit u) && Enum.IsDefined(u) ? u : d.Unit);
    }

    /// <summary>The saved settings (the test host gets the defaults).</summary>
    public static DistributionLimit Current
    {
      get
      {
        var s = Properties.Settings.Default;
        return FromSettings(s.DistributionLimitMode, s.DistributionMaxProjects, s.DistributionThreshold, s.DistributionThresholdUnit);
      }
    }
  }

  /// <summary>
  /// Splits the projects of the Visuell distribution card (sorted by duration, largest first) into the ones
  /// drawn on their own and the others, which the bar shows as ONE grey "Weitere N Projekte" segment and the
  /// legend as one row (the full list only on request). A year has well over 100 projects: one bar segment
  /// and one legend row each made the page take seconds to lay out and draw, and slivers of 0.1 % cannot
  /// be read anyway. Which projects are drawn on their own is the user's <see cref="DistributionLimit"/>.
  /// </summary>
  public static class ProjectDistribution
  {
    /// <summary>
    /// <paramref name="sortedDescending"/> must already be sorted by <paramref name="durationOf"/>, largest
    /// first. At least one project is always shown on its own (a bar that is only "Weitere" says nothing),
    /// and never a single project in <c>Others</c> - that one is simply shown too.
    /// </summary>
    public static (IReadOnlyList<T> Shown, IReadOnlyList<T> Others) Split<T>(IReadOnlyList<T> sortedDescending, Func<T, TimeSpan> durationOf, DistributionLimit limit)
    {
      int count = sortedDescending.Count;
      if (count == 0) return (sortedDescending, Array.Empty<T>());

      int shown;
      if (limit.Mode == DistributionLimitMode.Count)
      {
        shown = Math.Clamp(limit.MaxProjects, DistributionLimit.MinProjects, DistributionLimit.MaxProjectsLimit);
      }
      else
      {
        double total = sortedDescending.Sum(p => (double)durationOf(p).Ticks);
        double minTicks = limit.Unit == DistributionThresholdUnit.Hours
          ? TimeSpan.FromHours(limit.Threshold).Ticks
          : total * limit.Threshold / 100.0;
        shown = 0;
        while (shown < count && durationOf(sortedDescending[shown]).Ticks >= minTicks) shown++;
      }

      shown = Math.Max(1, shown);
      if (count - shown <= 1) return (sortedDescending, Array.Empty<T>());
      return (sortedDescending.Take(shown).ToList(), sortedDescending.Skip(shown).ToList());
    }

    /// <summary>Label of the combined segment / legend row.</summary>
    public static string RestLabel(int count) => count == 1 ? "1 weiteres Projekt" : $"Weitere {count} Projekte";
  }
}
