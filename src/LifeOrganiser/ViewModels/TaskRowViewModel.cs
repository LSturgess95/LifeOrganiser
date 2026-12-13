using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;

namespace LifeOrganiser.ViewModels;

/// <summary>What a row can do with its steps. The page that owns the row saves the change and redraws.</summary>
public sealed record StepActions(Action<int, bool> SetDone, Action<int, string> Add, Action<int, bool> Expanded);

/// <summary>One step of a one-off, shown under it on the One-offs page.</summary>
public partial class StepRowViewModel : ObservableObject
{
    private readonly Action<int, bool> _setDone;
    private readonly bool _loading;

    public StepRowViewModel(TaskStep step, Action<int, bool> setDone)
    {
        _loading = true;
        Id = step.Id;
        Title = step.Title;
        DurationText = Schedule.DurationText(step.DurationMinutes);
        _setDone = setDone;
        IsDone = step.IsDone;
        _loading = false;
    }

    public int Id { get; }
    public string Title { get; }
    public string DurationText { get; }

    [ObservableProperty] private bool _isDone;

    partial void OnIsDoneChanged(bool value)
    {
        if (!_loading) _setDone(Id, value);
    }
}

/// <summary>One task as shown in a list: title, how long, when due, and its tick box.</summary>
public partial class TaskRowViewModel : ObservableObject
{
    private readonly Action<TaskRowViewModel, bool> _onTick;
    private readonly Action<TaskRowViewModel, string>? _onNotesChanged;
    private readonly bool _loading;

    private readonly StepActions? _stepActions;

    public TaskRowViewModel(TaskItem item, DateOnly today, Action<TaskRowViewModel, bool> onTick,
        Action<TaskRowViewModel, string>? onNotesChanged = null, RecurringSection? section = null,
        IReadOnlyList<TaskStep>? steps = null, StepActions? stepActions = null, bool expanded = false)
    {
        _stepActions = stepActions;
        steps ??= [];
        StepsTotal = steps.Count;
        StepsDone = steps.Count(x => x.IsDone);
        StepsPercent = StepsTotal == 0 ? 0 : 100.0 * StepsDone / StepsTotal;
        StepsText = StepsTotal == 0 ? "" : StepsDone == StepsTotal ? $"All {StepsTotal} steps done" : $"{StepsDone} of {StepsTotal} steps done";
        var nextStep = steps.FirstOrDefault(x => !x.IsDone);
        NextStepText = nextStep is null ? "" :
            "Next step: " + nextStep.Title + (nextStep.DurationMinutes is int m ? $" ({Schedule.DurationText(m)})" : "");
        if (stepActions is not null)
            foreach (var st in steps) Steps.Add(new StepRowViewModel(st, stepActions.SetDone));
        _isExpanded = expanded;
        Section = section;
        Prefix = item.Kind == TaskKind.Recurring && section is not null ? $"{section.Name} - " : "";
        _loading = true;
        Item = item;
        _onTick = onTick;
        _onNotesChanged = onNotesChanged;
        Notes = item.Notes ?? "";

        IsDone = item.Kind switch
        {
            TaskKind.Recurring or TaskKind.RoutineStep => item.LastDoneOn == today,
            _ => item.CompletedAt is not null,
        };

        var due = IsDone && item.Kind == TaskKind.Recurring ? item.PreviousDue : item.NextDue;
        var days = due is null ? (int?)null : due.Value.DayNumber - today.DayNumber;
        IsOverdue = !IsDone && days < 0;
        DueText = IsDone && item.Kind == TaskKind.Recurring
            ? $"Done · next {Schedule.DueText(item.NextDue, today).ToLowerInvariant()}"
            : Schedule.DueText(due, today);

        Meta = item.Kind switch
        {
            TaskKind.Recurring when days < 0 && !IsDone => $"{section?.EveryText ?? item.Frequency.ToString()} · was due {DayName(due!.Value, today)}",
            TaskKind.Recurring => section?.EveryText ?? item.Frequency.ToString(),
            TaskKind.OneOff when StepsTotal > 0 => $"One-off · {StepsDone} of {StepsTotal} steps",
            TaskKind.OneOff => "One-off",
            TaskKind.ToBuy => "To buy",
            _ => "",
        };

        // How "fresh" a recurring task is: 100% just after doing it, 0% when it's due.
        if (item.Kind == TaskKind.Recurring && item.NextDue is not null)
        {
            var left = item.NextDue.Value.DayNumber - today.DayNumber;
            var period = section is null ? Schedule.PeriodDays(item.Frequency) : Schedule.PeriodDays(section);
            Freshness = left <= 0 ? 0 : Math.Clamp(100.0 * left / period, 4, 100);
        }
        Status = IsOverdue ? "Overdue" : days == 0 && !IsDone ? "Today" : "Fine";
        _loading = false;
    }

    public TaskItem Item { get; }

    /// <summary>True when you arrived here from a search result's "Go to", so the row stands out.</summary>
    public bool IsHighlighted { get; init; }
    public int Id => Item.Id;
    public string Title => Item.Title;

    /// <summary>"Weekly - " for recurring tasks on Today, so you can see which section they come from.</summary>
    public string Prefix { get; }
    public RecurringSection? Section { get; }
    public string DurationText => Schedule.DurationText(Item.DurationMinutes);
    public string DueText { get; }
    public string Meta { get; }
    public bool IsOverdue { get; }
    public bool IsRecurring => Item.Kind == TaskKind.Recurring;
    public bool IsToBuy => Item.Kind == TaskKind.ToBuy;
    public double Freshness { get; }

    // ---------- Steps (one-offs only) ----------

    public int StepsTotal { get; }
    public int StepsDone { get; }
    public double StepsPercent { get; }
    public bool HasSteps => StepsTotal > 0;
    /// <summary>"2 of 5 steps done".</summary>
    public string StepsText { get; }
    /// <summary>"Next step: First coat (2 h)", for Today. Empty when there are no steps left.</summary>
    public string NextStepText { get; }
    public ObservableCollection<StepRowViewModel> Steps { get; } = new();
    /// <summary>One-offs on the One-offs page can have steps added.</summary>
    public bool CanHaveSteps => _stepActions is not null && Item.Kind == TaskKind.OneOff;
    public string ExpandText => IsExpanded ? "▾" : "▸";
    public string AddStepsLabel => HasSteps ? StepsText : "+ Add steps";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExpandText))]
    private bool _isExpanded;

    partial void OnIsExpandedChanged(bool value) => _stepActions?.Expanded(Id, value);

    [RelayCommand] private void ToggleSteps() => IsExpanded = !IsExpanded;

    [ObservableProperty] private string _addStepText = "";

    [RelayCommand]
    private void AddStep()
    {
        if (string.IsNullOrWhiteSpace(AddStepText) || _stepActions is null) return;
        var text = AddStepText;
        AddStepText = "";
        _stepActions.Add(Id, text);
    }

    /// <summary>"Overdue", "Today" or "Fine": the views colour rows from this.</summary>
    public string Status { get; }

    [ObservableProperty]
    private bool _isDone;

    partial void OnIsDoneChanged(bool value)
    {
        if (!_loading) _onTick(this, value);
    }

    /// <summary>To-buy notes: links, sizes, prices. Saved when the box loses focus.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FirstLink), nameof(HasLink))]
    private string _notes = "";

    partial void OnNotesChanged(string value)
    {
        if (!_loading) _onNotesChanged?.Invoke(this, value);
    }

    /// <summary>The first web address in the notes, if any, so it can be opened with one click.</summary>
    public string? FirstLink => Regex.Match(Notes, @"https?://\S+") is { Success: true } m ? m.Value : null;
    public bool HasLink => FirstLink is not null;

    [RelayCommand]
    private void OpenLink()
    {
        if (FirstLink is { } url) Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
    }

    private static string DayName(DateOnly due, DateOnly today)
    {
        var ago = today.DayNumber - due.DayNumber;
        return ago switch
        {
            1 => "yesterday",
            < 7 => due.DayOfWeek.ToString(),
            _ => $"{ago} days ago",
        };
    }
}
