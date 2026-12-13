using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;

namespace LifeOrganiser.ViewModels;

public partial class TodayViewModel : ObservableObject, IPage
{
    private readonly TaskService _tasks;
    private readonly Action<string> _navigate;

    public TodayViewModel(TaskService tasks, Action<string> navigate)
    {
        _tasks = tasks;
        _navigate = navigate;
    }

    public ObservableCollection<TaskRowViewModel> Overdue { get; } = new();
    public ObservableCollection<TaskRowViewModel> DueToday { get; } = new();
    public ObservableCollection<TaskRowViewModel> RoutineSteps { get; } = new();
    public ObservableCollection<TaskRowViewModel> QuickWins { get; } = new();
    public ObservableCollection<string> ToBuyPreview { get; } = new();
    public int[] MinuteOptions { get; } = { 5, 15, 30, 60 };

    [ObservableProperty] private string _greeting = "";
    [ObservableProperty] private string _dateText = "";
    [ObservableProperty] private int _doneCount;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private int _overdueLeft;
    [ObservableProperty] private int _todayLeft;
    [ObservableProperty] private string _routineTitle = "";
    [ObservableProperty] private string _routineHint = "";
    [ObservableProperty] private string _routineProgress = "";
    [ObservableProperty] private int _toBuyCount;
    [ObservableProperty] private int _newThoughts;
    [ObservableProperty] private int _selectedMinutes = 15;
    [ObservableProperty] private string _quickText = "";
    [ObservableProperty] private string _quickPreview = "";
    [ObservableProperty] private string _quickConfirmation = "";

    partial void OnSelectedMinutesChanged(int value) => LoadQuickWins();

    partial void OnQuickTextChanged(string value)
    {
        QuickConfirmation = "";
        QuickPreview = string.IsNullOrWhiteSpace(value)
            ? ""
            : "Will be saved as: " + _tasks.Parse(value, EntryKind.OneOff).Describe(_tasks.Today);
    }

    public void Refresh()
    {
        var now = DateTime.Now;
        var today = _tasks.Today;
        Greeting = now.Hour switch { < 12 => "Good morning", < 18 => "Good afternoon", _ => "Good evening" };
        DateText = now.ToString("dddd d MMMM");

        var snap = _tasks.GetToday();
        _sections = snap.Sections.ToDictionary(s => s.Id);
        Fill(Overdue, snap.Overdue, today);
        Fill(DueToday, snap.DueToday, today);
        Fill(RoutineSteps, snap.RoutineSteps, today);

        var all = Overdue.Concat(DueToday).ToList();
        TotalCount = all.Count;
        DoneCount = all.Count(r => r.IsDone);
        Progress = TotalCount == 0 ? 0 : 100.0 * DoneCount / TotalCount;
        OverdueLeft = Overdue.Count(r => !r.IsDone);
        TodayLeft = DueToday.Count(r => !r.IsDone);

        RoutineTitle = (snap.RoutineIsNow ? "NOW: " : "LATER: ") + snap.Routine.ToString().ToUpperInvariant() + " ROUTINE";
        RoutineHint = RoutineSteps.Count == 0
            ? "No steps yet. Add them under Routines."
            : "Resets every day.";
        RoutineProgress = RoutineSteps.Count == 0 ? "" : $"{RoutineSteps.Count(r => r.IsDone)} of {RoutineSteps.Count}";

        ToBuyCount = snap.ToBuy.Count;
        ToBuyPreview.Clear();
        foreach (var t in snap.ToBuy.Take(5)) ToBuyPreview.Add(t.Title);
        NewThoughts = snap.NewThoughts;

        LoadQuickWins();
    }

    private void LoadQuickWins() => Fill(QuickWins, _tasks.GetQuickWins(SelectedMinutes), _tasks.Today);

    private Dictionary<int, RecurringSection> _sections = new();

    private void Fill(ObservableCollection<TaskRowViewModel> target, IEnumerable<TaskItem> items, DateOnly today)
    {
        target.Clear();
        var list = items.ToList();
        var steps = _tasks.GetStepsFor(list.Where(t => t.Kind == TaskKind.OneOff).Select(t => t.Id));
        foreach (var t in list)
        {
            var section = t.SectionId is int id ? _sections.GetValueOrDefault(id) : null;
            target.Add(new TaskRowViewModel(t, today, OnTick, section: section, steps: steps.GetValueOrDefault(t.Id)));
        }
    }

    private void OnTick(TaskRowViewModel row, bool done)
    {
        if (done) _tasks.Complete(row.Id);
        else _tasks.Uncomplete(row.Id);
        // Refresh after the click has finished so the list isn't rebuilt mid-binding.
        Dispatcher.CurrentDispatcher.BeginInvoke(Refresh, DispatcherPriority.Background);
    }

    [RelayCommand]
    private void AddQuick()
    {
        if (string.IsNullOrWhiteSpace(QuickText)) return;
        var entry = _tasks.Parse(QuickText, EntryKind.OneOff);
        // Typed on Today with no date: assume today.
        if (entry.Kind == EntryKind.OneOff && entry.Due is null) entry = entry with { Due = _tasks.Today };
        var message = _tasks.Add(entry);
        QuickText = "";
        QuickConfirmation = $"{message}: \"{entry.Title}\"";
        Refresh();
    }

    [RelayCommand]
    private void PushToTomorrow(TaskRowViewModel? row)
    {
        if (row is null) return;
        _tasks.PushToTomorrow(row.Id);
        Refresh();
    }

    /// <summary>Quick win chosen: put it on today's list.</summary>
    [RelayCommand]
    private void DoToday(TaskRowViewModel? row)
    {
        if (row is null) return;
        var item = row.Item;
        item.NextDue = _tasks.Today;
        _tasks.Update(item);
        Refresh();
    }

    [RelayCommand] private void GoToBuy() => _navigate("ToBuy");
    [RelayCommand] private void GoThoughts() => _navigate("Thoughts");
    [RelayCommand] private void GoRoutines() => _navigate("Routines");
}
