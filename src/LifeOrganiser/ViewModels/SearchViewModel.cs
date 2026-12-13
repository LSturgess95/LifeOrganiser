using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;
using LifeOrganiser.Services;

namespace LifeOrganiser.ViewModels;

public enum SearchFilter { All, Tasks, ToBuy, Thoughts }

/// <summary>One search result: the matching text split for highlighting, where it lives, and what you can do with it.</summary>
public sealed class SearchResultViewModel
{
    public SearchResultViewModel(string text, string query, string where, bool isDone, string? notes = null, string noteLabel = "Notes: ")
    {
        NoteLabel = noteLabel;
        var m = SearchText.Find(text, query) ?? new TextMatch(text, "", "");
        Before = m.Before; Hit = m.Hit; After = m.After;
        Where = where;
        IsDone = isDone;
        if (SearchText.Find(notes, query) is { } n)
        {
            HasNoteMatch = true;
            NoteBefore = n.Before; NoteHit = n.Hit; NoteAfter = n.After;
        }
    }

    public TaskItem? Task { get; init; }
    public Thought? Thought { get; init; }

    public string Before { get; }
    public string Hit { get; }
    public string After { get; }
    public string Where { get; }
    public bool IsDone { get; }

    public bool HasNoteMatch { get; }
    /// <summary>"Notes: " for to-buy notes, "Step: " for a matching step of a one-off.</summary>
    public string NoteLabel { get; }
    public string NoteBefore { get; } = "";
    public string NoteHit { get; } = "";
    public string NoteAfter { get; } = "";

    /// <summary>"Tick", "Untick", "Bought" or "Not bought". Empty for thoughts.</summary>
    public string TickLabel { get; init; } = "";
    public bool CanTick => TickLabel.Length > 0;
    public bool CanEdit => Task is not null;
    public bool CanGoTo { get; init; }
    public bool CanShowHistory { get; init; }
    public bool IsThought => Thought is not null;
    public bool IsDismissedThought => Thought?.Status == ThoughtStatus.Dismissed;
    public bool IsOpenThought => Thought is not null && !IsDismissedThought;
}

/// <summary>A heading ("TASKS · 3") and its results.</summary>
public sealed record SearchGroupViewModel(string Heading, IReadOnlyList<SearchResultViewModel> Results);

/// <summary>The search page. The text comes from the sidebar search box; see <see cref="MainViewModel.SearchText"/>.</summary>
public partial class SearchViewModel : ObservableObject, IPage
{
    private readonly TaskService _tasks;
    private readonly IDialogs _dialogs;

    public SearchViewModel(TaskService tasks, IDialogs dialogs)
    {
        _tasks = tasks;
        _dialogs = dialogs;
    }

    /// <summary>Set by the main window: open the list (or Thoughts) the item lives on, with it highlighted.</summary>
    public Action<TaskItem?, Thought?>? GoToItem { get; set; }

    /// <summary>Set by the main window: open Statistics > Task history on this task.</summary>
    public Action<int>? ShowHistory { get; set; }

    /// <summary>Set by the main window: something changed, so sidebar counts need updating.</summary>
    public Action? DataChanged { get; set; }

    [ObservableProperty] private string _query = "";
    [ObservableProperty] private bool _includeDone;
    [ObservableProperty] private SearchFilter _filter = SearchFilter.All;

    partial void OnQueryChanged(string value) => Refresh();
    partial void OnIncludeDoneChanged(bool value) => Refresh();
    partial void OnFilterChanged(SearchFilter value) => Refresh();

    // The filter chips are radio buttons bound to these.
    public bool IsAll { get => Filter == SearchFilter.All; set { if (value) Filter = SearchFilter.All; } }
    public bool IsTasks { get => Filter == SearchFilter.Tasks; set { if (value) Filter = SearchFilter.Tasks; } }
    public bool IsToBuy { get => Filter == SearchFilter.ToBuy; set { if (value) Filter = SearchFilter.ToBuy; } }
    public bool IsThoughts { get => Filter == SearchFilter.Thoughts; set { if (value) Filter = SearchFilter.Thoughts; } }

    [ObservableProperty] private string _headline = "";
    [ObservableProperty] private string _allLabel = "All";
    [ObservableProperty] private string _tasksLabel = "Tasks";
    [ObservableProperty] private string _toBuyLabel = "To buy";
    [ObservableProperty] private string _thoughtsLabel = "Thoughts";
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private string _addAsThoughtLabel = "";

    public ObservableCollection<SearchGroupViewModel> Groups { get; } = new();

    public void Refresh()
    {
        OnPropertyChanged(nameof(IsAll)); OnPropertyChanged(nameof(IsTasks));
        OnPropertyChanged(nameof(IsToBuy)); OnPropertyChanged(nameof(IsThoughts));
        Groups.Clear();

        var q = Query.Trim();
        if (q.Length == 0)
        {
            Headline = "Start typing to search everything.";
            IsEmpty = false;
            AllLabel = "All"; TasksLabel = "Tasks"; ToBuyLabel = "To buy"; ThoughtsLabel = "Thoughts";
            return;
        }

        var today = _tasks.Today;
        var found = _tasks.Search(q, IncludeDone);
        var sections = _tasks.GetSections();
        var withHistory = _tasks.TaskIdsWithHistory();
        var steps = _tasks.GetStepsFor(found.Tasks.Where(t => t.Kind == TaskKind.OneOff).Select(t => t.Id));

        var tasks = found.Tasks.Where(t => t.Kind != TaskKind.ToBuy).Select(t => TaskResult(t, q, today, sections, withHistory, steps)).ToList();
        var toBuy = found.Tasks.Where(t => t.Kind == TaskKind.ToBuy).Select(t => TaskResult(t, q, today, sections, withHistory, steps)).ToList();
        var thoughts = found.Thoughts.Select(t => ThoughtResult(t, q)).ToList();
        var total = tasks.Count + toBuy.Count + thoughts.Count;

        AllLabel = $"All {total}";
        TasksLabel = $"Tasks {tasks.Count}";
        ToBuyLabel = $"To buy {toBuy.Count}";
        ThoughtsLabel = $"Thoughts {thoughts.Count}";

        void AddGroup(SearchFilter f, string name, List<SearchResultViewModel> rows)
        {
            if (rows.Count > 0 && (Filter == SearchFilter.All || Filter == f))
                Groups.Add(new SearchGroupViewModel($"{name} · {rows.Count}", rows));
        }
        AddGroup(SearchFilter.Tasks, "TASKS", tasks);
        AddGroup(SearchFilter.ToBuy, "TO BUY", toBuy);
        AddGroup(SearchFilter.Thoughts, "THOUGHTS", thoughts);

        Headline = total == 0
            ? $"Nothing matches \"{q}\"{(IncludeDone ? "" : ", not counting finished items")}."
            : $"{total} result{(total == 1 ? "" : "s")} for \"{q}\", across tasks, to-buy items and their notes, and thoughts.";
        IsEmpty = total == 0;
        AddAsThoughtLabel = $"+ Add \"{q}\" as a thought";
    }

    private static SearchResultViewModel TaskResult(TaskItem t, string q, DateOnly today,
        IReadOnlyList<RecurringSection> sections, HashSet<int> withHistory, Dictionary<int, List<TaskStep>> steps)
    {
        var taskSteps = steps.GetValueOrDefault(t.Id) ?? [];
        var section = sections.FirstOrDefault(s => s.Id == t.SectionId);
        var duration = Schedule.DurationText(t.DurationMinutes);
        var tail = string.IsNullOrEmpty(duration) ? "" : $" · {duration}";
        bool done;
        string where;
        switch (t.Kind)
        {
            case TaskKind.Recurring:
                done = t.LastDoneOn == today;
                where = $"Recurring › {section?.Name ?? t.Frequency.ToString()} · "
                      + (done ? $"ticked today, next {Schedule.DueText(t.NextDue, today).ToLowerInvariant()}"
                              : Schedule.DueText(t.NextDue, today).ToLowerInvariant()) + tail;
                break;
            case TaskKind.RoutineStep:
                done = t.LastDoneOn == today;
                where = $"Routines › {t.Routine}" + (done ? " · ticked today" : "");
                break;
            case TaskKind.ToBuy:
                done = t.CompletedAt is not null;
                where = done ? $"To buy · bought {t.CompletedAt:d MMM}" : "To buy";
                break;
            default:
                done = t.CompletedAt is not null;
                where = "One-offs · " + (done ? $"ticked {t.CompletedAt:d MMM}"
                    : t.NextDue is null ? "no due day" : Schedule.DueText(t.NextDue, today).ToLowerInvariant()) + tail
                    + (taskSteps.Count > 0 ? $" · {taskSteps.Count(x => x.IsDone)} of {taskSteps.Count} steps" : "");
                break;
        }

        // Show the matching step when it's a step (not the task's name) that matched.
        var stepHit = SearchText.Find(t.Title, q) is null
            ? taskSteps.FirstOrDefault(x => SearchText.Find(x.Title, q) is not null)?.Title
            : null;
        var detail = t.Kind == TaskKind.ToBuy ? t.Notes : stepHit;
        return new SearchResultViewModel(t.Title, q, where, done, detail, t.Kind == TaskKind.ToBuy ? "Notes: " : "Step: ")
        {
            Task = t,
            TickLabel = t.Kind == TaskKind.ToBuy ? (done ? "Not bought" : "Bought") : (done ? "Untick" : "Tick"),
            // Lists hide finished one-offs and bought items, so there is nowhere to go to for those.
            CanGoTo = !done || t.Kind is TaskKind.Recurring or TaskKind.RoutineStep,
            CanShowHistory = withHistory.Contains(t.Id),
        };
    }

    private static SearchResultViewModel ThoughtResult(Thought t, string q)
    {
        var status = t.Status switch { ThoughtStatus.Kept => "Kept as a note", ThoughtStatus.Dismissed => "Done with", _ => "New" };
        return new SearchResultViewModel(t.Text, q, $"Thoughts · {status} · {t.CreatedAt:d MMM}", t.Status == ThoughtStatus.Dismissed)
        {
            Thought = t,
            CanGoTo = t.Status != ThoughtStatus.Dismissed,
        };
    }

    private void Changed()
    {
        Refresh();
        DataChanged?.Invoke();
    }

    [RelayCommand]
    private void Tick(SearchResultViewModel? r)
    {
        if (r?.Task is null) return;
        if (r.IsDone) _tasks.Uncomplete(r.Task.Id);
        else _tasks.Complete(r.Task.Id);
        Changed();
    }

    [RelayCommand]
    private void Edit(SearchResultViewModel? r)
    {
        if (r?.Task is null) return;
        if (TaskEditing.Edit(_tasks, _dialogs, r.Task)) Changed();
    }

    [RelayCommand]
    private void GoTo(SearchResultViewModel? r)
    {
        if (r is not null) GoToItem?.Invoke(r.Task, r.Thought);
    }

    [RelayCommand]
    private void History(SearchResultViewModel? r)
    {
        if (r?.Task is not null) ShowHistory?.Invoke(r.Task.Id);
    }

    [RelayCommand]
    private void MakeTask(SearchResultViewModel? r)
    {
        if (r?.Thought is null) return;
        _tasks.ConvertThought(r.Thought.Id, EntryKind.OneOff);
        Changed();
    }

    [RelayCommand]
    private void DoneWithThought(SearchResultViewModel? r)
    {
        if (r?.Thought is null) return;
        _tasks.SetThoughtStatus(r.Thought.Id, ThoughtStatus.Dismissed);
        Changed();
    }

    [RelayCommand]
    private void RestoreThought(SearchResultViewModel? r)
    {
        if (r?.Thought is null) return;
        _tasks.SetThoughtStatus(r.Thought.Id, ThoughtStatus.New);
        Changed();
    }

    [RelayCommand]
    private void AddAsThought()
    {
        var q = Query.Trim();
        if (q.Length == 0) return;
        _tasks.Add(new ParsedEntry(q, EntryKind.Thought, Frequency.None, null, null));
        Changed();
    }
}
