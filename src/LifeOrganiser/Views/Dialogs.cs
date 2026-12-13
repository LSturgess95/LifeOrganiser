using System.Windows;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Services;

namespace LifeOrganiser.Views;

public sealed class Dialogs : IDialogs
{
    public bool EditTask(TaskItem item, IReadOnlyList<RecurringSection> sections) => EditTaskWindow.Edit(item, sections);

    public (string Name, int Count, IntervalUnit Unit)? EditSection(RecurringSection? existing) => SectionWindow.Show(existing);

    public (bool Ok, int? MoveTo) ConfirmDeleteSection(RecurringSection section, int taskCount, IReadOnlyList<RecurringSection> others)
        => DeleteSectionWindow.Show(section, taskCount, others);

    public bool Confirm(string message) =>
        MessageBox.Show(message, "Life Organiser", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
}
