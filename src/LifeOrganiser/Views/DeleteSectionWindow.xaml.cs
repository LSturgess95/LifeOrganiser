using System.Windows;
using LifeOrganiser.Core.Models;

namespace LifeOrganiser.Views;

/// <summary>Confirms deleting a section and asks what to do with its tasks: move them, or delete them too.</summary>
public partial class DeleteSectionWindow : Window
{
    private DeleteSectionWindow(RecurringSection section, int taskCount, IReadOnlyList<RecurringSection> others)
    {
        InitializeComponent();
        Heading.Text = $"Delete \"{section.Name}\"?";
        if (taskCount == 0)
        {
            Detail.Text = "It has no tasks.";
            Choices.Visibility = Visibility.Collapsed;
        }
        else
        {
            Detail.Text = taskCount == 1 ? "It has 1 task. What should happen to it?" : $"It has {taskCount} tasks. What should happen to them?";
            Target.ItemsSource = others;
            Target.SelectedIndex = others.Count > 0 ? 0 : -1;
            if (others.Count == 0)
            {
                MoveOption.IsEnabled = false;
                Target.IsEnabled = false;
                DeleteOption.IsChecked = true;
            }
        }
    }

    public int? MoveTo { get; private set; }

    public static (bool Ok, int? MoveTo) Show(RecurringSection section, int taskCount, IReadOnlyList<RecurringSection> others)
    {
        var w = new DeleteSectionWindow(section, taskCount, others) { Owner = Application.Current.MainWindow };
        return w.ShowDialog() == true ? (true, w.MoveTo) : (false, null);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        MoveTo = MoveOption.IsChecked == true && Target.SelectedValue is int id ? id : null;
        DialogResult = true;
    }
}
