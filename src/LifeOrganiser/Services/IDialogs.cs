using LifeOrganiser.Core.Models;

namespace LifeOrganiser.Services;

/// <summary>Pop-up boxes the view models need. Implemented by Views/Dialogs so view models stay free of windows.</summary>
public interface IDialogs
{
    /// <summary>Edit a task in place. True if saved. For one-offs pass the steps as lines; they come back edited.</summary>
    bool EditTask(TaskItem item, IReadOnlyList<RecurringSection> sections, List<string>? stepLines = null);

    /// <summary>New (existing = null) or edit section. Null if cancelled.</summary>
    (string Name, int Count, IntervalUnit Unit)? EditSection(RecurringSection? existing);

    /// <summary>Confirm deleting a section. Ok = false if cancelled; MoveTo = null means delete its tasks too.</summary>
    (bool Ok, int? MoveTo) ConfirmDeleteSection(RecurringSection section, int taskCount, IReadOnlyList<RecurringSection> others);

    bool Confirm(string message);
}
