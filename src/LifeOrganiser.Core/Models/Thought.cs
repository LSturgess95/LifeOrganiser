namespace LifeOrganiser.Core.Models;

public enum ThoughtStatus
{
    New = 0,
    Kept = 1,
    Dismissed = 2,
}

/// <summary>Anything captured that isn't a task (yet): ideas, things to remember, notes.</summary>
public class Thought
{
    public int Id { get; set; }
    public string Text { get; set; } = "";
    public ThoughtStatus Status { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
