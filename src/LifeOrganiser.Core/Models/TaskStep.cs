namespace LifeOrganiser.Core.Models;

/// <summary>One step of a bigger one-off, e.g. "First coat" in "Paint the hallway".</summary>
public class TaskStep
{
    public int Id { get; set; }
    public int TaskId { get; set; }
    public string Title { get; set; } = "";
    public int? DurationMinutes { get; set; }
    public DateTime? DoneAt { get; set; }
    public int SortOrder { get; set; }

    public bool IsDone => DoneAt is not null;
}
