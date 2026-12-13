using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;

namespace LifeOrganiser.ViewModels;

/// <summary>How a big number is coloured: Plain, Accent (on time), Late or Good.</summary>
public enum Tone { Plain, Accent, Late, Good }

/// <summary>One big-number tile, e.g. "Done on time / 79% / ticked on or before the due day".</summary>
public sealed record StatTile(string Label, string Value, string Sub, Tone Tone = Tone.Plain);

/// <summary>A bar of the weekly chart, already scaled to pixels.</summary>
public sealed record WeekBarViewModel(string Label, int Total, double OnTimeHeight, double LateHeight, string Tip);

/// <summary>A row of "On time, by section", with star widths for the filled and empty parts of the bar.</summary>
public sealed record GroupBarViewModel(string Name, string PercentText, GridLength Filled, GridLength Empty);

public sealed record SlipViewModel(string Task, string Group, string Text);

public sealed record TimelinePointViewModel(double Fraction, bool Late, string Tip);

public sealed record TimelineRowViewModel(string Name, IReadOnlyList<TimelinePointViewModel> Points);

public sealed record RecentViewModel(string Date, string Task, string Due, string Result, bool Late);

public sealed record PickOption(string Key, string Name);

internal static class StatsText
{
    public static string Days(double? d) => d switch
    {
        null => "-",
        1 => "1 day",
        _ => $"{d:0.#} days",
    };

    public static string Minutes(int m) => m switch
    {
        0 => "0 h",
        < 60 => $"{m} min",
        _ => $"{m / 60.0:0.#} h",
    };

    public static GridLength Star(double v) => new(Math.Max(0, v), GridUnitType.Star);
}

/// <summary>Statistics > Summary: big numbers for a period, the weekly chart, sections and slips.</summary>
public partial class StatsSummaryViewModel : ObservableObject, IPage
{
    private readonly TaskService _tasks;
    private const double ChartHeight = 140;

    public StatsSummaryViewModel(TaskService tasks) => _tasks = tasks;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLast30), nameof(IsLast3Months), nameof(IsAllTime))]
    private StatsPeriod _period = StatsPeriod.Last30Days;

    public bool IsLast30 { get => Period == StatsPeriod.Last30Days; set { if (value) Period = StatsPeriod.Last30Days; } }
    public bool IsLast3Months { get => Period == StatsPeriod.Last3Months; set { if (value) Period = StatsPeriod.Last3Months; } }
    public bool IsAllTime { get => Period == StatsPeriod.AllTime; set { if (value) Period = StatsPeriod.AllTime; } }

    partial void OnPeriodChanged(StatsPeriod value) => Refresh();

    [ObservableProperty] private string _headline = "";
    [ObservableProperty] private bool _hasData;

    public ObservableCollection<StatTile> Tiles { get; } = new();
    public ObservableCollection<WeekBarViewModel> Weeks { get; } = new();
    public ObservableCollection<GroupBarViewModel> Groups { get; } = new();
    public ObservableCollection<SlipViewModel> Slips { get; } = new();

    public void Refresh()
    {
        var all = _tasks.GetCompletions();
        var s = StatsCalculator.Summary(all, _tasks.GetSections(), Period, _tasks.Today);
        Headline = s.Headline;
        HasData = all.Count > 0;

        var diff = s.ThisWeek - s.LastWeek;
        var weekText = $"{s.ThisWeek} this week, " + (diff switch
        {
            0 => "same as last week",
            > 0 => $"{diff} more than last week",
            _ => $"{-diff} fewer than last week",
        });
        Tiles.Clear();
        Tiles.Add(new StatTile("Tasks done", s.Total.ToString(), weekText));
        Tiles.Add(new StatTile("Done on time", s.OnTimePercent is int p ? $"{p}%" : "-",
            "ticked on or before the due day", Tone.Accent));
        Tiles.Add(new StatTile("When late, on average", StatsText.Days(s.AvgDaysLate),
            s.AvgDaysLate is null ? "nothing late" : "past the due day", Tone.Late));
        Tiles.Add(new StatTile("One-offs take", StatsText.Days(s.AvgOneOffDays), "on average, from adding to ticking"));
        Tiles.Add(new StatTile("Streak", StatsText.Days(s.CurrentStreak),
            Period == StatsPeriod.AllTime ? $"days in a row with something ticked (best {s.BestStreak})"
                                          : "days in a row with something ticked", Tone.Good));
        Tiles.Add(new StatTile("Time spent", StatsText.Minutes(s.TotalMinutes), "added up from task durations"));

        var max = Math.Max(1, s.Weeks.Max(w => w.Total));
        Weeks.Clear();
        foreach (var w in s.Weeks)
            Weeks.Add(new WeekBarViewModel(w.WeekStart.ToString("d MMM"), w.Total,
                ChartHeight * w.OnTime / max, ChartHeight * w.Late / max,
                $"Week of {w.WeekStart:d MMM}: {w.OnTime} on time, {w.Late} late"));

        Groups.Clear();
        foreach (var g in s.Groups)
            Groups.Add(new GroupBarViewModel(g.Name, $"{g.Percent}%", StatsText.Star(g.Percent), StatsText.Star(100 - g.Percent)));

        Slips.Clear();
        foreach (var x in s.Slips)
            Slips.Add(new SlipViewModel(x.Task, x.Group,
                $"late {x.LateCount} of {x.Total} times, avg {StatsText.Days(x.AvgDaysLate)}"));
    }
}

/// <summary>Statistics > Task history: pick a section or one task and see when it was done.</summary>
public partial class TaskHistoryViewModel : ObservableObject, IPage
{
    private readonly TaskService _tasks;
    private string? _sectionKey;
    private string? _taskKey;
    private bool _loading;

    public TaskHistoryViewModel(TaskService tasks) => _tasks = tasks;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTaskMode), nameof(PickLabel), nameof(RecentNameHeader))]
    private bool _isSectionMode = true;

    public bool IsTaskMode { get => !IsSectionMode; set { if (value) IsSectionMode = false; } }
    public string PickLabel => IsSectionMode ? "Section" : "Task";
    public string RecentNameHeader => IsSectionMode ? "Task" : "Section";

    partial void OnIsSectionModeChanged(bool value) => Refresh();

    /// <summary>Switches to "One task" and picks this task (from a search result's "History").</summary>
    public void ShowTask(int taskId)
    {
        _taskKey = taskId.ToString();
        if (IsSectionMode) IsSectionMode = false; // refreshes
        else Refresh();
    }

    [ObservableProperty] private IReadOnlyList<PickOption> _options = [];
    [ObservableProperty] private string? _selectedKey;

    partial void OnSelectedKeyChanged(string? value)
    {
        if (_loading || value is null) return;
        if (IsSectionMode) _sectionKey = value; else _taskKey = value;
        Load();
    }

    [ObservableProperty] private string _summary = "";
    [ObservableProperty] private bool _hasData;
    [ObservableProperty] private string _fromText = "";
    public ObservableCollection<StatTile> Tiles { get; } = new();
    public ObservableCollection<TimelineRowViewModel> Rows { get; } = new();
    public ObservableCollection<string> AxisLabels { get; } = new();
    public ObservableCollection<RecentViewModel> Recent { get; } = new();

    public void Refresh()
    {
        var all = _tasks.GetCompletions();
        var sections = _tasks.GetSections();
        _loading = true;
        Options = IsSectionMode
            ? StatsCalculator.Groups(all, sections).Select(g => new PickOption(g.Key, g.Name)).ToList()
            : StatsCalculator.Tasks(all, sections).Select(t => new PickOption(t.TaskId.ToString(), t.Name)).ToList();
        var want = IsSectionMode ? _sectionKey : _taskKey;
        if (want is null || Options.All(o => o.Key != want)) want = Options.FirstOrDefault()?.Key;
        SelectedKey = null;
        SelectedKey = want;
        _loading = false;
        if (IsSectionMode) _sectionKey = want; else _taskKey = want;
        Load(all, sections);
    }

    private void Load() => Load(_tasks.GetCompletions(), _tasks.GetSections());

    private void Load(IReadOnlyList<Completion> all, IReadOnlyList<RecurringSection> sections)
    {
        Tiles.Clear(); Rows.Clear(); AxisLabels.Clear(); Recent.Clear();
        if (SelectedKey is null)
        {
            HasData = false;
            Summary = IsSectionMode ? "Nothing to show yet. Tick some tasks and come back."
                                    : "No task has been ticked yet. Tick some tasks and come back.";
            return;
        }

        var h = IsSectionMode
            ? StatsCalculator.History(all, sections, SelectedKey, null, _tasks.Today)
            : StatsCalculator.History(all, sections, null, int.Parse(SelectedKey), _tasks.Today);
        HasData = h.Count > 0;
        Summary = h.Summary;

        Tiles.Add(new StatTile("Times done", h.Count.ToString(), h.RangeText));
        Tiles.Add(new StatTile("Done on time", h.OnTimePercent is int p ? $"{p}%" : "-",
            h.DueCount == 0 ? "no due days to compare" : $"{h.OnTimeCount} of {h.DueCount} times", Tone.Accent));
        Tiles.Add(new StatTile("When late, on average", StatsText.Days(h.AvgDaysLate),
            h.LateCount == 1 ? "1 late time" : $"{h.LateCount} late times", Tone.Late));
        Tiles.Add(new StatTile("Average gap", StatsText.Days(h.AvgGapDays),
            h.TargetText is null ? "between ticks" : $"between ticks (aim: {h.TargetText})"));

        foreach (var r in h.Rows)
            Rows.Add(new TimelineRowViewModel(r.Name, r.Points.Select(x => new TimelinePointViewModel(x.Fraction, x.Late, x.Tip)).ToList()));

        // Labels sit in the middle of five equal columns: at 10%, 30%, 50%, 70% and 90% of the range.
        var span = h.To.DayNumber - h.From.DayNumber;
        foreach (var f in new[] { 0.1, 0.3, 0.5, 0.7, 0.9 })
            AxisLabels.Add(h.From.AddDays((int)Math.Round(span * f)).ToString("d MMM"));

        foreach (var c in h.Recent)
            Recent.Add(new RecentViewModel(c.CompletedOn.ToString("ddd d MMM"),
                IsSectionMode ? c.TaskTitle : StatsCalculator.GroupName(c, sections),
                c.DueOn?.ToString("ddd d MMM") ?? "-",
                StatsCalculator.ResultText(c), c.IsLate));
    }
}
