using System.Windows;
using LifeOrganiser.Core.Models;

namespace LifeOrganiser.Views;

/// <summary>Small dialog to fix a task's name, duration, frequency, due date or steps.</summary>
public partial class EditTaskWindow : Window
{
    private readonly TaskItem _item;
    private readonly List<string>? _stepLines;

    private EditTaskWindow(TaskItem item, IReadOnlyList<RecurringSection> sections, List<string>? stepLines)
    {
        InitializeComponent();
        _item = item;
        _stepLines = stepLines;
        StepsPanel.Visibility = stepLines is null ? Visibility.Collapsed : Visibility.Visible;
        StepsBox.Text = stepLines is null ? "" : string.Join(Environment.NewLine, stepLines);
        TitleBox.Text = item.Title;
        DurationBox.Text = item.DurationMinutes?.ToString() ?? "";

        var isRecurring = item.Kind == TaskKind.Recurring;
        FrequencyPanel.Visibility = isRecurring ? Visibility.Visible : Visibility.Collapsed;
        SectionBox.ItemsSource = sections;
        SectionBox.SelectedValue = item.SectionId;

        DuePanel.Visibility = item.Kind is TaskKind.RoutineStep ? Visibility.Collapsed : Visibility.Visible;
        DueBox.SelectedDate = item.NextDue?.ToDateTime(TimeOnly.MinValue);

        Loaded += (_, _) => { TitleBox.Focus(); TitleBox.SelectAll(); };
    }

    /// <summary>
    /// Shows the dialog. Returns true and updates <paramref name="item"/> if the user saved.
    /// Pass <paramref name="stepLines"/> (one-offs) to edit steps too; it's replaced with the saved lines.
    /// </summary>
    public static bool Edit(TaskItem item, IReadOnlyList<RecurringSection> sections, List<string>? stepLines = null)
    {
        var w = new EditTaskWindow(item, sections, stepLines) { Owner = Application.Current.MainWindow };
        return w.ShowDialog() == true;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var title = TitleBox.Text.Trim();
        if (title.Length == 0)
        {
            ShowError("Give it a name.");
            return;
        }

        int? minutes = null;
        if (DurationBox.Text.Trim().Length > 0)
        {
            if (!int.TryParse(DurationBox.Text.Trim(), out var m) || m <= 0)
            {
                ShowError("Minutes should be a whole number, like 15.");
                return;
            }
            minutes = m;
        }

        if (_item.Kind == TaskKind.Recurring && DueBox.SelectedDate is null)
        {
            ShowError("Recurring tasks need a next due date.");
            return;
        }

        if (_stepLines is not null)
        {
            _stepLines.Clear();
            _stepLines.AddRange(StepsBox.Text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));
        }

        _item.Title = title;
        _item.DurationMinutes = minutes;
        if (_item.Kind == TaskKind.Recurring && SectionBox.SelectedValue is int sectionId) _item.SectionId = sectionId;
        _item.NextDue = DueBox.SelectedDate is DateTime d ? DateOnly.FromDateTime(d) : null;
        DialogResult = true;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
