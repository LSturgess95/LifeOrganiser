using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;

namespace LifeOrganiser.ViewModels;

public class ThoughtRowViewModel
{
    public ThoughtRowViewModel(Thought t, bool highlighted = false)
    {
        IsHighlighted = highlighted;
        Id = t.Id;
        Text = t.Text;
        var today = DateTime.Today;
        When = t.CreatedAt.Date == today ? $"Today, {t.CreatedAt:h:mm tt}"
            : t.CreatedAt.Date == today.AddDays(-1) ? $"Yesterday, {t.CreatedAt:h:mm tt}"
            : t.CreatedAt.ToString("ddd d MMM, h:mm tt");
    }

    public int Id { get; }
    public string Text { get; }
    public string When { get; }

    /// <summary>True when you arrived here from a search result's "Go to".</summary>
    public bool IsHighlighted { get; }
}

public partial class ThoughtsViewModel : ObservableObject, IPage
{
    private readonly TaskService _tasks;

    public ThoughtsViewModel(TaskService tasks) => _tasks = tasks;

    public ObservableCollection<ThoughtRowViewModel> NewThoughts { get; } = new();
    public ObservableCollection<ThoughtRowViewModel> KeptNotes { get; } = new();

    /// <summary>The thought to highlight after "Go to" from search.</summary>
    public int? HighlightId { get; set; }

    [ObservableProperty] private string _dumpText = "";
    [ObservableProperty] private string _confirmation = "";

    public void Refresh()
    {
        NewThoughts.Clear();
        foreach (var t in _tasks.GetThoughts(ThoughtStatus.New)) NewThoughts.Add(new ThoughtRowViewModel(t, t.Id == HighlightId));
        KeptNotes.Clear();
        foreach (var t in _tasks.GetThoughts(ThoughtStatus.Kept)) KeptNotes.Add(new ThoughtRowViewModel(t, t.Id == HighlightId));
    }

    /// <summary>Each non-empty line of the brain dump becomes its own thought.</summary>
    [RelayCommand]
    private void SaveDump()
    {
        var lines = DumpText.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        foreach (var line in lines)
            _tasks.Add(new ParsedEntry(line, EntryKind.Thought, Frequency.None, null, null));
        DumpText = "";
        Confirmation = lines.Count switch { 0 => "", 1 => "Saved 1 thought", _ => $"Saved {lines.Count} thoughts" };
        Refresh();
    }

    [RelayCommand] private void MakeTask(ThoughtRowViewModel? t) => Convert(t, EntryKind.OneOff);
    [RelayCommand] private void MakeToBuy(ThoughtRowViewModel? t) => Convert(t, EntryKind.ToBuy);

    [RelayCommand]
    private void Keep(ThoughtRowViewModel? t)
    {
        if (t is null) return;
        _tasks.SetThoughtStatus(t.Id, ThoughtStatus.Kept);
        Refresh();
    }

    [RelayCommand]
    private void Dismiss(ThoughtRowViewModel? t)
    {
        if (t is null) return;
        _tasks.SetThoughtStatus(t.Id, ThoughtStatus.Dismissed);
        Refresh();
    }

    private void Convert(ThoughtRowViewModel? t, EntryKind kind)
    {
        if (t is null) return;
        Confirmation = _tasks.ConvertThought(t.Id, kind) + $": \"{t.Text}\"";
        Refresh();
    }
}
