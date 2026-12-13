using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;
using LifeOrganiser.Services;

namespace LifeOrganiser.ViewModels;

public enum ListTab
{
    Routines,
    Recurring,
    ToBuy,
    OneOffs,
}

/// <summary>A titled group of rows, e.g. "Weekly" or "Half hour". Routine groups also have their own add box.</summary>
public partial class TaskGroupViewModel : ObservableObject
{
    private readonly Action<string>? _onAdd;

    private readonly Action? _onEdit;
    private readonly Action? _onDelete;

    public TaskGroupViewModel(string title, string hint, IEnumerable<TaskRowViewModel> items,
        Action<string>? onAdd = null, string addPlaceholder = "Add a step...",
        Action? onEdit = null, Action? onDelete = null)
    {
        Title = title;
        AddPlaceholder = addPlaceholder;
        _onEdit = onEdit;
        _onDelete = onDelete;
        Hint = hint;
        Items = new ObservableCollection<TaskRowViewModel>(items);
        _onAdd = onAdd;
    }

    public string Title { get; }
    public string Hint { get; }
    public ObservableCollection<TaskRowViewModel> Items { get; }
    public bool CanAdd => _onAdd is not null;
    public string AddPlaceholder { get; }

    /// <summary>Recurring sections can be edited and deleted.</summary>
    public bool CanEdit => _onEdit is not null;

    [RelayCommand] private void EditGroup() => _onEdit?.Invoke();
    [RelayCommand] private void DeleteGroup() => _onDelete?.Invoke();

    [ObservableProperty] private string _addText = "";

    [RelayCommand]
    private void Add()
    {
        if (string.IsNullOrWhiteSpace(AddText)) return;
        _onAdd?.Invoke(AddText);
        AddText = "";
    }
}

public partial class ListsViewModel : ObservableObject, IPage
{
    private readonly TaskService _tasks;
    private readonly IDialogs _dialogs;
    private readonly DispatcherTimer _refreshSoon;

    public ListsViewModel(TaskService tasks, IDialogs dialogs)
    {
        _tasks = tasks;
        _dialogs = dialogs;
        // After ticking a one-off or to-buy item, leave it visible briefly before it disappears.
        _refreshSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _refreshSoon.Tick += (_, _) => { _refreshSoon.Stop(); Refresh(); };
    }

    public ObservableCollection<TaskGroupViewModel> Groups { get; } = new();

    /// <summary>One-offs whose steps are open, so they stay open when the list is redrawn.</summary>
    private readonly HashSet<int> _expanded = new();
    private StepActions? _stepActionsCache;
    private StepActions _stepActions => _stepActionsCache ??= new StepActions(
        SetDone: (stepId, done) =>
        {
            _tasks.SetStepDone(stepId, done);
            _refreshSoon.Stop();
            _refreshSoon.Start();
        },
        Add: (taskId, text) =>
        {
            _tasks.AddStep(taskId, text);
            _expanded.Add(taskId);
            Refresh();
        },
        Expanded: (taskId, open) =>
        {
            if (open) _expanded.Add(taskId); else _expanded.Remove(taskId);
        });

    [ObservableProperty] private ListTab _tab = ListTab.Recurring;
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private string _addPlaceholder = "";
    [ObservableProperty] private bool _showAddBar = true;
    [ObservableProperty] private bool _showNewSection;
    /// <summary>How many group cards sit side by side.</summary>
    [ObservableProperty] private int _groupColumns = 2;
    [ObservableProperty] private string _addText = "";
    [ObservableProperty] private string _addPreview = "";

    partial void OnTabChanged(ListTab value) => Refresh();

    /// <summary>The task to highlight after "Go to" from search. Cleared when you pick a list from the sidebar.</summary>
    public int? HighlightId { get; set; }

    partial void OnAddTextChanged(string value) =>
        AddPreview = string.IsNullOrWhiteSpace(value) ? "" : "Will be saved as: " + ParseForTab(value).Describe(_tasks.Today);

    public void Refresh()
    {
        var today = _tasks.Today;
        var sections = _tasks.GetSections();
        var stepsByTask = Tab == ListTab.OneOffs
            ? _tasks.GetStepsFor(_tasks.GetByKind(TaskKind.OneOff).Select(t => t.Id))
            : new Dictionary<int, List<TaskStep>>();
        TaskRowViewModel Row(TaskItem t) => new(t, today, OnTick, (row, notes) => _tasks.SetNotes(row.Id, notes),
            sections.FirstOrDefault(s => s.Id == t.SectionId),
            stepsByTask.GetValueOrDefault(t.Id), Tab == ListTab.OneOffs ? _stepActions : null, _expanded.Contains(t.Id))
            { IsHighlighted = t.Id == HighlightId };
        Groups.Clear();
        // Routines and Recurring have an add box inside each group instead of one at the top.
        ShowAddBar = Tab is ListTab.ToBuy or ListTab.OneOffs;
        ShowNewSection = Tab == ListTab.Recurring;
        GroupColumns = Tab switch { ListTab.Routines => 3, ListTab.ToBuy => 1, _ => 2 };

        switch (Tab)
        {
            case ListTab.Routines:
                Title = "Routines";
                Description = "Checklists that reset every day. Today shows the one that matches the time: morning until 12, evening 5 to 9 pm, bedtime after 9 pm.";
                foreach (var (routine, hint) in new[] { (Routine.Morning, "Until 12 pm"), (Routine.Evening, "5 pm to 9 pm"), (Routine.Bedtime, "From 9 pm") })
                {
                    var steps = _tasks.GetRoutineSteps(routine).Select(Row);
                    Groups.Add(new TaskGroupViewModel(routine.ToString(), hint, steps, text =>
                    {
                        _tasks.AddRoutineStep(routine, text);
                        Refresh();
                    }));
                }
                break;

            case ListTab.Recurring:
                Title = "Recurring";
                Description = "Each section has its own repeat, and its tasks follow that schedule. The bar empties as a task gets closer to due. Tick it and the next one is scheduled for you.";
                var recurring = _tasks.GetByKind(TaskKind.Recurring);
                foreach (var section in sections)
                {
                    var s = section;
                    var items = recurring.Where(t => t.SectionId == s.Id).OrderBy(t => t.NextDue).Select(Row).ToList();
                    Groups.Add(new TaskGroupViewModel(s.Name, s.EveryText, items,
                        text => AddRecurring(text, s),
                        $"Add a {s.Name} task, e.g. \"water plants 5m\"",
                        onEdit: () => EditSection(s),
                        onDelete: () => DeleteSection(s)));
                }
                break;

            case ListTab.ToBuy:
                Title = "To buy";
                Description = "A simple shopping list. Use the notes under each item for links, sizes or prices. Tick things off once they're bought.";
                AddPlaceholder = "Add something to buy...";
                Groups.Add(new TaskGroupViewModel("", "", _tasks.GetByKind(TaskKind.ToBuy).Select(Row)));
                break;

            case ListTab.OneOffs:
                Title = "One-offs";
                Description = "Grouped by how long they take, so you can grab one that fits the time you have.";
                AddPlaceholder = "Add a one-off job, e.g. \"fix gate 30m\"";
                var oneOffs = _tasks.GetByKind(TaskKind.OneOff);
                var buckets = new (string Title, string Hint, Func<int?, bool> Fits)[]
                {
                    ("Quick", "Under 15 minutes", m => m < 15),
                    ("Half hour", "15 to 30 minutes", m => m is >= 15 and <= 30),
                    ("An hour or two", "31 minutes to 2 hours", m => m is > 30 and <= 120),
                    ("Projects", "Over 2 hours: break into steps", m => m > 120),
                    ("No time set", "Edit to add how long it takes", m => m is null),
                };
                foreach (var b in buckets)
                {
                    var items = oneOffs.Where(t => b.Fits(t.DurationMinutes)).OrderBy(t => t.DurationMinutes).Select(Row).ToList();
                    if (items.Count > 0 || b.Title != "No time set")
                        Groups.Add(new TaskGroupViewModel(b.Title, b.Hint, items));
                }
                break;
        }
    }

    private ParsedEntry ParseForTab(string text)
    {
        var today = _tasks.Today;
        var e = _tasks.Parse(text, EntryKind.OneOff);
        return Tab switch
        {
            ListTab.ToBuy => e with { Kind = EntryKind.ToBuy, Frequency = Frequency.None },
            ListTab.Recurring => e with
            {
                Kind = EntryKind.Recurring,
                Frequency = e.Frequency == Frequency.None ? Frequency.Weekly : e.Frequency,
                Due = e.Due ?? today,
            },
            _ => e.Kind == EntryKind.Thought ? e with { Kind = EntryKind.OneOff } : e,
        };
    }

    /// <summary>Adds to a Weekly/Monthly group: the frequency comes from the group, due today unless a day is typed.</summary>
    private void AddRecurring(string text, RecurringSection section)
    {
        var e = _tasks.Parse(text, EntryKind.Recurring);
        _tasks.Add(e with { Kind = EntryKind.Recurring, SectionName = section.Name, Due = e.Due ?? _tasks.Today });
        Refresh();
    }

    [RelayCommand]
    private void NewSection()
    {
        if (_dialogs.EditSection(null) is not { } r) return;
        _tasks.AddSection(r.Name, r.Count, r.Unit);
        Refresh();
    }

    private void EditSection(RecurringSection section)
    {
        if (_dialogs.EditSection(section) is not { } r) return;
        _tasks.UpdateSection(section.Id, r.Name, r.Count, r.Unit);
        Refresh();
    }

    private void DeleteSection(RecurringSection section)
    {
        var count = _tasks.CountTasksInSection(section.Id);
        var others = _tasks.GetSections().Where(s => s.Id != section.Id).ToList();
        var (ok, moveTo) = _dialogs.ConfirmDeleteSection(section, count, others);
        if (!ok) return;
        _tasks.DeleteSection(section.Id, moveTo);
        Refresh();
    }

    [RelayCommand]
    private void Add()
    {
        if (string.IsNullOrWhiteSpace(AddText)) return;
        _tasks.Add(ParseForTab(AddText));
        AddText = "";
        Refresh();
    }

    private void OnTick(TaskRowViewModel row, bool done)
    {
        if (done) _tasks.Complete(row.Id);
        else _tasks.Uncomplete(row.Id);
        _refreshSoon.Stop();
        _refreshSoon.Start();
    }

    [RelayCommand]
    private void Edit(TaskRowViewModel? row)
    {
        if (row is null) return;
        if (TaskEditing.Edit(_tasks, _dialogs, row.Item)) Refresh();
    }

    [RelayCommand]
    private void Delete(TaskRowViewModel? row)
    {
        if (row is null) return;
        if (!_dialogs.Confirm($"Delete \"{row.Title}\"?")) return;
        _tasks.Delete(row.Id);
        Refresh();
    }
}
