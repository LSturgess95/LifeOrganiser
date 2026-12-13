using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;
using LifeOrganiser.Services;

namespace LifeOrganiser.ViewModels;

/// <summary>Opens the Edit box for a task (with its steps, for one-offs) and saves what changed.</summary>
public static class TaskEditing
{
    /// <returns>True if something was saved.</returns>
    public static bool Edit(TaskService tasks, IDialogs dialogs, TaskItem item)
    {
        List<string>? lines = item.Kind == TaskKind.OneOff
            ? tasks.GetSteps(item.Id).Select(TaskService.StepAsText).ToList()
            : null;
        var before = lines is null ? null : string.Join("\n", lines);
        if (!dialogs.EditTask(item, tasks.GetSections(), lines)) return false;
        tasks.Update(item);
        if (lines is not null && string.Join("\n", lines) != before) tasks.SetSteps(item.Id, lines);
        return true;
    }
}
