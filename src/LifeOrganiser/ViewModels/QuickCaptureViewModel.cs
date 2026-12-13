using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;

namespace LifeOrganiser.ViewModels;

/// <summary>The small Ctrl+Space window: one line of text, saved without any forms.</summary>
public partial class QuickCaptureViewModel : ObservableObject
{
    private readonly TaskService _tasks;

    public QuickCaptureViewModel(TaskService tasks)
    {
        _tasks = tasks;
        Update();
    }

    /// <summary>Raised after a save, with a confirmation message.</summary>
    public event EventHandler<string>? Saved;

    [ObservableProperty] private string _text = "";
    [ObservableProperty] private bool _modeAuto = true;
    [ObservableProperty] private bool _modeTask;
    [ObservableProperty] private bool _modeThought;
    [ObservableProperty] private bool _modeToBuy;
    [ObservableProperty] private string _goesTo = "";
    [ObservableProperty] private string _repeats = "";
    [ObservableProperty] private string _takes = "";
    [ObservableProperty] private string _due = "";

    partial void OnTextChanged(string value) => Update();
    partial void OnModeAutoChanged(bool value) => Update();
    partial void OnModeTaskChanged(bool value) => Update();
    partial void OnModeThoughtChanged(bool value) => Update();
    partial void OnModeToBuyChanged(bool value) => Update();

    public void Reset()
    {
        Text = "";
        ModeAuto = true;
    }

    private ParsedEntry Parse()
    {
        var e = _tasks.Parse(Text, EntryKind.Thought);
        if (ModeTask && e.Kind is EntryKind.Thought or EntryKind.ToBuy) e = e with { Kind = EntryKind.OneOff };
        if (ModeThought) e = e with { Kind = EntryKind.Thought, Frequency = Frequency.None, DurationMinutes = null, Due = null };
        if (ModeToBuy) e = e with { Kind = EntryKind.ToBuy, Frequency = Frequency.None };
        return e;
    }

    private void Update()
    {
        var e = Parse();
        GoesTo = e.Kind switch
        {
            EntryKind.Thought => "Thoughts",
            EntryKind.Recurring => e.SectionName ?? Schedule.DefaultSectionFor(e.Frequency == Frequency.None ? Frequency.Weekly : e.Frequency).Name,
            EntryKind.ToBuy => "To buy",
            _ => "One-offs",
        };
        Repeats = e.Kind != EntryKind.Recurring ? "–"
            : e.SectionName is { } name ? _tasks.GetSections().FirstOrDefault(s => s.Name == name)?.EveryText ?? "–"
            : e.Frequency == Frequency.None ? "Weekly" : e.Frequency.ToString();
        Takes = e.DurationMinutes is null ? "–" : Schedule.DurationText(e.DurationMinutes);
        Due = e.Due is null ? "–" : Schedule.DueText(e.Due, _tasks.Today);
    }

    [RelayCommand]
    private void Save()
    {
        if (string.IsNullOrWhiteSpace(Text)) return;
        var e = Parse();
        var message = _tasks.Add(e);
        Reset();
        Saved?.Invoke(this, $"{message}: \"{e.Title}\"");
    }
}
