namespace LifeOrganiser.Core.Models;

/// <summary>Which list a task lives in.</summary>
public enum TaskKind
{
    OneOff = 0,
    Recurring = 1,
    ToBuy = 2,
    RoutineStep = 3,
}

public enum Frequency
{
    None = 0,
    Daily = 1,
    Weekly = 2,
    Monthly = 3,
}

public enum Routine
{
    None = 0,
    Morning = 1,
    Evening = 2,
    Bedtime = 3,
}

/// <summary>
/// One row of the old Notion "Life tasks" database: a recurring chore, a one-off job,
/// something to buy, or one step of a daily routine.
/// </summary>
public class TaskItem
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public TaskKind Kind { get; set; }
    /// <summary>
    /// Legacy repeat setting from before sections existed. Still filled in by the quick-add parser
    /// ("weekly", "monthly") to pick a section; the schedule itself comes from <see cref="SectionId"/>.
    /// </summary>
    public Frequency Frequency { get; set; }

    /// <summary>Recurring tasks: the section they belong to, which sets how often they repeat.</summary>
    public int? SectionId { get; set; }
    public Routine Routine { get; set; }

    /// <summary>Roughly how long it takes, in minutes.</summary>
    public int? DurationMinutes { get; set; }

    /// <summary>When it is next due. Null means "whenever" (most one-offs and to-buy items).</summary>
    public DateOnly? NextDue { get; set; }

    /// <summary>One-offs and to-buy items are finished once; this is set when they are.</summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>Recurring tasks and routine steps: the last day they were ticked.</summary>
    public DateOnly? LastDoneOn { get; set; }

    /// <summary>Recurring tasks: what NextDue was before the last tick, so a tick can be undone.</summary>
    public DateOnly? PreviousDue { get; set; }

    /// <summary>Free text: links, sizes, prices... Used mainly for to-buy items.</summary>
    public string? Notes { get; set; }

    /// <summary>How many times "Not today" has pushed it back since it was last ticked.</summary>
    public int TimesPushed { get; set; }

    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public bool IsCompleted => CompletedAt is not null;
}
