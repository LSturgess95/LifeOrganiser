namespace LifeOrganiser.Core.Models;

/// <summary>
/// One tick of a task, kept for the Statistics pages. Names are copied in at the time of the tick,
/// so history survives the task or its section being renamed or deleted.
/// </summary>
public class Completion
{
    public int Id { get; set; }

    /// <summary>The task that was ticked. Not a foreign key: the task may be deleted later.</summary>
    public int TaskId { get; set; }
    public string TaskTitle { get; set; } = "";
    public TaskKind Kind { get; set; }

    /// <summary>Recurring tasks: the section at the time of the tick.</summary>
    public int? SectionId { get; set; }
    public string? SectionName { get; set; }
    /// <summary>Recurring tasks: the section's repeat at the time, e.g. "Every 3 days".</summary>
    public string? RepeatText { get; set; }
    /// <summary>Recurring tasks: roughly how many days the repeat is (a month counts as 30).</summary>
    public int? RepeatDays { get; set; }
    public Routine Routine { get; set; }

    public DateTime CompletedAt { get; set; }
    public DateOnly CompletedOn { get; set; }

    /// <summary>The day it was due. Null when it had no due date (routines, most to-buy items).</summary>
    public DateOnly? DueOn { get; set; }
    /// <summary>Days after the due day it was ticked: 0 = on the day, negative = early. Null with no due date.</summary>
    public int? DaysLate { get; set; }

    /// <summary>When the task was first added.</summary>
    public DateTime TaskCreatedAt { get; set; }
    /// <summary>One-offs and to-buy items: days from adding it to ticking it.</summary>
    public double? DaysToFinish { get; set; }
    /// <summary>Recurring tasks: days since it was last ticked (null the first time).</summary>
    public int? DaysSinceLastDone { get; set; }

    /// <summary>The task's duration estimate at the time, in minutes.</summary>
    public int? DurationMinutes { get; set; }
    /// <summary>How many times "Not today" pushed it back before this tick.</summary>
    public int TimesPushed { get; set; }

    /// <summary>True for rows rebuilt from data saved before history existed (less detail).</summary>
    public bool IsBackfilled { get; set; }

    public bool IsLate => DaysLate > 0;
}
