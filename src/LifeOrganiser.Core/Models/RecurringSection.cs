namespace LifeOrganiser.Core.Models;

public enum IntervalUnit
{
    Days = 0,
    Weeks = 1,
    Months = 2,
}

/// <summary>
/// A group of recurring tasks that share a repeat, e.g. "Weekly" (every 1 week)
/// or "Self Care" (every 3 days). Ticking a task schedules it again using its section's repeat.
/// </summary>
public class RecurringSection
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int IntervalCount { get; set; } = 1;
    public IntervalUnit IntervalUnit { get; set; } = IntervalUnit.Weeks;
    public int SortOrder { get; set; }

    /// <summary>"Every week", "Every 3 days".</summary>
    public string EveryText
    {
        get
        {
            var unit = IntervalUnit switch { IntervalUnit.Days => "day", IntervalUnit.Weeks => "week", _ => "month" };
            return IntervalCount == 1 ? $"Every {unit}" : $"Every {IntervalCount} {unit}s";
        }
    }
}
