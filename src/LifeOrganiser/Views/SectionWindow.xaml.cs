using System.Windows;
using LifeOrganiser.Core.Models;

namespace LifeOrganiser.Views;

/// <summary>Create or edit a recurring section: a name and "repeat every N days/weeks/months".</summary>
public partial class SectionWindow : Window
{
    private (string, int, IntervalUnit)? _result;

    private SectionWindow(RecurringSection? existing)
    {
        InitializeComponent();
        if (existing is not null)
        {
            Heading.Text = "Edit section";
            NameBox.Text = existing.Name;
            CountBox.Text = existing.IntervalCount.ToString();
            Days.IsChecked = existing.IntervalUnit == IntervalUnit.Days;
            Weeks.IsChecked = existing.IntervalUnit == IntervalUnit.Weeks;
            Months.IsChecked = existing.IntervalUnit == IntervalUnit.Months;
        }
        UpdateSummary();
        Loaded += (_, _) => { NameBox.Focus(); NameBox.SelectAll(); };
    }

    public static (string Name, int Count, IntervalUnit Unit)? Show(RecurringSection? existing)
    {
        var w = new SectionWindow(existing) { Owner = Application.Current.MainWindow };
        return w.ShowDialog() == true ? w._result : null;
    }

    private IntervalUnit Unit => Days.IsChecked == true ? IntervalUnit.Days
        : Months.IsChecked == true ? IntervalUnit.Months : IntervalUnit.Weeks;

    private void Changed(object sender, RoutedEventArgs e) => UpdateSummary();

    private void UpdateSummary()
    {
        if (Summary is null) return; // called while the window is still loading
        var name = string.IsNullOrWhiteSpace(NameBox.Text) ? "This section" : NameBox.Text.Trim();
        if (!int.TryParse(CountBox.Text, out var n) || n < 1)
        {
            Summary.Text = "";
            return;
        }
        var every = new RecurringSection { IntervalCount = n, IntervalUnit = Unit }.EveryText.ToLowerInvariant();
        Summary.Text = $"{name}: {every}. Ticking a task schedules it again {every.Replace("every ", "")} later.";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            ShowError("Give the section a name.");
            return;
        }
        if (!int.TryParse(CountBox.Text.Trim(), out var n) || n < 1 || n > 365)
        {
            ShowError("Repeat every should be a whole number, like 3.");
            return;
        }
        _result = (name, n, Unit);
        DialogResult = true;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
