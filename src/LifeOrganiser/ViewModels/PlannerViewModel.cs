using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;
using LifeOrganiser.Services;

namespace LifeOrganiser.ViewModels;

/// <summary>One card on the planner: a task on a day, or in "Not planned yet".</summary>
public sealed class PlannerCardViewModel
{
    public PlannerCardViewModel(PlannerItem item, Brush colour)
    {
        Item = item;
        Colour = colour;
        Title = item.SectionName is { } s ? $"{s} - {item.Title}" : item.Title;
        var parts = new List<string>();
        if (item.IsDone) parts.Add("✓ done");
        if (item.IsRepeat) parts.Add("↻ repeat");
        if (Schedule.DurationText(item.DurationMinutes) is { Length: > 0 } d) parts.Add(d);
        if (item.StepsTotal > 0) parts.Add($"{item.StepsDone}/{item.StepsTotal} steps");
        Meta = string.Join(" · ", parts);
    }

    public PlannerItem Item { get; }
    public int TaskId => Item.TaskId;
    public string Title { get; }
    public string Meta { get; }
    public Brush Colour { get; }
    public bool IsDone => Item.IsDone;
    public bool IsRepeat => Item.IsRepeat;
    /// <summary>Repeats and ticked cards stay where they are.</summary>
    public bool CanMove => !Item.IsDone && !Item.IsRepeat;
    public bool IsFaded => Item.IsDone || Item.IsRepeat;
}

public partial class PlannerDayViewModel : ObservableObject
{
    public PlannerDayViewModel(PlannerDay day, DateOnly today, int overdue, IEnumerable<PlannerCardViewModel> cards)
    {
        Date = day.Date;
        IsToday = day.Date == today;
        IsPast = day.Date < today;
        Name = day.Date.ToString("ddd d") + (IsToday ? " · Today" : "");
        TotalText = Schedule.DurationText(day.TotalMinutes == 0 ? null : day.TotalMinutes);
        OverdueText = IsToday && overdue > 0 ? $"{overdue} overdue · on Today" : "";
        Cards = new ObservableCollection<PlannerCardViewModel>(cards);
    }

    public DateOnly Date { get; }
    public string Name { get; }
    public bool IsToday { get; }
    public bool IsPast { get; }
    public string TotalText { get; }
    public string OverdueText { get; }
    public ObservableCollection<PlannerCardViewModel> Cards { get; }

    /// <summary>True while a card is dragged over this day and can be dropped here.</summary>
    [ObservableProperty] private bool _isDropTarget;
}

public sealed record LegendEntry(string Name, Brush Colour);

/// <summary>The Planner page: a Monday-to-Sunday week with recurring tasks and one-offs on their days.</summary>
public partial class PlannerViewModel : ObservableObject, IPage
{
    private static readonly Brush[] SectionColours = new[] { "#5B8DEF", "#B48CFF", "#4CC26A", "#2BB5A8", "#E77FB3", "#E3B341", "#F5A065" }
        .Select(Freeze).ToArray();
    private static readonly Brush OneOffColour = Freeze("#8A94A3");

    private static Brush Freeze(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    private readonly TaskService _tasks;
    private readonly IDialogs _dialogs;

    public PlannerViewModel(TaskService tasks, IDialogs dialogs)
    {
        _tasks = tasks;
        _dialogs = dialogs;
        _weekStart = Planner.WeekStart(tasks.Today);
    }

    /// <summary>Set by the main window: open a page by its sidebar key.</summary>
    public Action<string>? Navigate { get; set; }

    /// <summary>Set by the main window: something changed, so sidebar counts need updating.</summary>
    public Action? DataChanged { get; set; }

    private DateOnly _weekStart;

    public ObservableCollection<PlannerDayViewModel> Days { get; } = new();
    public ObservableCollection<PlannerCardViewModel> NotPlanned { get; } = new();
    public ObservableCollection<LegendEntry> Legend { get; } = new();

    [ObservableProperty] private string _weekLabel = "";
    [ObservableProperty] private bool _isThisWeek;
    [ObservableProperty] private string _overdueText = "";

    /// <summary>True while a planned one-off is being dragged, so "Not planned yet" shows it can take it back.</summary>
    [ObservableProperty] private bool _isNotPlannedDropTarget;

    public void Refresh()
    {
        var today = _tasks.Today;
        var sections = _tasks.GetSections();
        Brush ColourOf(PlannerItem i) => i.SectionIndex is int n ? SectionColours[n % SectionColours.Length] : OneOffColour;
        var week = _tasks.GetPlannerWeek(_weekStart);

        Days.Clear();
        foreach (var d in week.Days)
            Days.Add(new PlannerDayViewModel(d, today, week.OverdueCount, d.Items.Select(i => new PlannerCardViewModel(i, ColourOf(i)))));
        NotPlanned.Clear();
        foreach (var i in week.NotPlanned) NotPlanned.Add(new PlannerCardViewModel(i, ColourOf(i)));

        Legend.Clear();
        for (var n = 0; n < sections.Count; n++) Legend.Add(new LegendEntry(sections[n].Name, SectionColours[n % SectionColours.Length]));
        Legend.Add(new LegendEntry("One-off", OneOffColour));

        var end = _weekStart.AddDays(6);
        var range = _weekStart.Month == end.Month ? $"{_weekStart.Day} to {end:d MMM}" : $"{_weekStart:d MMM} to {end:d MMM}";
        var thisWeek = Planner.WeekStart(today);
        IsThisWeek = _weekStart == thisWeek;
        WeekLabel = _weekStart == thisWeek ? $"This week · {range}"
            : _weekStart == thisWeek.AddDays(7) ? $"Next week · {range}"
            : _weekStart == thisWeek.AddDays(-7) ? $"Last week · {range}"
            : range;
        OverdueText = IsThisWeek || week.OverdueCount == 0 ? "" : $"{week.OverdueCount} overdue: see Today";
    }

    [RelayCommand] private void PreviousWeek() { _weekStart = _weekStart.AddDays(-7); Refresh(); }
    [RelayCommand] private void NextWeek() { _weekStart = _weekStart.AddDays(7); Refresh(); }
    [RelayCommand] private void ThisWeek() { _weekStart = Planner.WeekStart(_tasks.Today); Refresh(); }
    [RelayCommand] private void GoToday() => Navigate?.Invoke("Today");

    /// <summary>Whether <paramref name="card"/> can be dropped on <paramref name="day"/> (null = "Not planned yet").</summary>
    public bool CanDrop(PlannerCardViewModel card, DateOnly? day)
    {
        if (!card.CanMove) return false;
        if (day is null) return card.Item.Kind == TaskKind.OneOff; // recurring tasks always have a day
        return day >= _tasks.Today;
    }

    /// <summary>Moves a card: sets the task's due day (or clears it for a one-off going back to "Not planned yet").</summary>
    public void Drop(PlannerCardViewModel card, DateOnly? day)
    {
        if (!CanDrop(card, day)) return;
        _tasks.SetDue(card.TaskId, day);
        Refresh();
        DataChanged?.Invoke();
    }

    /// <summary>Double-clicking a card opens the Edit box.</summary>
    [RelayCommand]
    private void Edit(PlannerCardViewModel? card)
    {
        if (card is null || _tasks.GetTask(card.TaskId) is not { } item) return;
        if (!TaskEditing.Edit(_tasks, _dialogs, item)) return;
        Refresh();
        DataChanged?.Invoke();
    }
}
