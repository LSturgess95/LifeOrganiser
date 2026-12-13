using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LifeOrganiser.ViewModels;

/// <summary>The main window: a sidebar and whichever page is selected.</summary>
public partial class MainViewModel : ObservableObject
{
    public MainViewModel(Func<Action<string>, TodayViewModel> today, ListsViewModel lists,
        ThoughtsViewModel thoughts, SettingsViewModel settings,
        StatsSummaryViewModel statsSummary, TaskHistoryViewModel taskHistory)
    {
        StatsSummary = statsSummary;
        TaskHistory = taskHistory;
        Today = today(Navigate);
        Lists = lists;
        Thoughts = thoughts;
        Settings = settings;
        Navigate("Today");
    }

    public TodayViewModel Today { get; }
    public ListsViewModel Lists { get; }
    public ThoughtsViewModel Thoughts { get; }
    public SettingsViewModel Settings { get; }
    public StatsSummaryViewModel StatsSummary { get; }
    public TaskHistoryViewModel TaskHistory { get; }

    [ObservableProperty] private IPage? _currentPage;

    /// <summary>Which sidebar item is selected: Today, Thoughts, Routines, Recurring, ToBuy, OneOffs, StatsSummary, TaskHistory or Settings.</summary>
    [ObservableProperty] private string _selected = "";

    [RelayCommand]
    public void Navigate(string key)
    {
        if (Selected == key) Refresh();
        else Selected = key; // OnSelectedChanged does the switch
    }

    // The sidebar radio buttons are bound two-way to Selected, so clicking one lands here too.
    partial void OnSelectedChanged(string value)
    {
        var key = value;
        IPage page = key switch
        {
            "Thoughts" => Thoughts,
            "Settings" => Settings,
            "StatsSummary" => StatsSummary,
            "TaskHistory" => TaskHistory,
            "Routines" or "Recurring" or "ToBuy" or "OneOffs" => Lists,
            _ => Today,
        };
        if (page == Lists) Lists.Tab = Enum.Parse<ListTab>(key);
        CurrentPage = page;
        Refresh();
    }

    /// <summary>Reloads the visible page (e.g. after a quick capture or when the window is brought back).</summary>
    public void Refresh()
    {
        CurrentPage?.Refresh();
        Today.Refresh(); // keeps sidebar counts right
        OnPropertyChanged(nameof(TodayLeft));
        OnPropertyChanged(nameof(NewThoughtCount));
    }

    public int TodayLeft => Today.OverdueLeft + Today.TodayLeft;
    public int NewThoughtCount => Today.NewThoughts;
}
