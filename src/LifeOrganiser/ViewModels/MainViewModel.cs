using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LifeOrganiser.ViewModels;

/// <summary>The main window: a sidebar and whichever page is selected.</summary>
public partial class MainViewModel : ObservableObject
{
    public MainViewModel(Func<Action<string>, TodayViewModel> today, ListsViewModel lists,
        ThoughtsViewModel thoughts, SettingsViewModel settings,
        StatsSummaryViewModel statsSummary, TaskHistoryViewModel taskHistory, SearchViewModel search,
        PlannerViewModel planner)
    {
        Planner = planner;
        Planner.Navigate = Navigate;
        Planner.DataChanged = Refresh;
        Search = search;
        Search.GoToItem = GoTo;
        Search.ShowHistory = ShowHistory;
        Search.DataChanged = Refresh;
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
    public SearchViewModel Search { get; }
    public PlannerViewModel Planner { get; }

    // ---------- Search ----------

    private string _beforeSearch = "Today";
    private bool _keepSearchText;
    private bool _keepHighlight;

    /// <summary>The sidebar search box. Typing opens the Search page; clearing it goes back to where you were.</summary>
    [ObservableProperty] private string _searchText = "";

    partial void OnSearchTextChanged(string value)
    {
        if (_keepSearchText) return;
        if (string.IsNullOrWhiteSpace(value))
        {
            Search.Query = "";
            if (Selected == "Search") Selected = _beforeSearch;
            return;
        }
        if (Selected != "Search")
        {
            _beforeSearch = Selected;
            _keepSearchText = true;
            Selected = "Search";
            _keepSearchText = false;
        }
        Search.Query = value;
    }

    /// <summary>Esc in the search box: clear it and go back.</summary>
    [RelayCommand]
    private void ClearSearch()
    {
        if (SearchText.Length > 0) SearchText = "";
        else if (Selected == "Search") Selected = _beforeSearch;
    }

    private void GoTo(Core.Models.TaskItem? task, Core.Models.Thought? thought)
    {
        _keepHighlight = true;
        if (task is not null)
        {
            Lists.HighlightId = task.Id;
            var key = task.Kind switch
            {
                Core.Models.TaskKind.Recurring => "Recurring",
                Core.Models.TaskKind.RoutineStep => "Routines",
                Core.Models.TaskKind.ToBuy => "ToBuy",
                _ => "OneOffs",
            };
            LeaveSearch(key);
        }
        else if (thought is not null)
        {
            Thoughts.HighlightId = thought.Id;
            LeaveSearch("Thoughts");
        }
        _keepHighlight = false;
    }

    private void ShowHistory(int taskId)
    {
        TaskHistory.ShowTask(taskId);
        LeaveSearch("TaskHistory");
    }

    /// <summary>Goes to a page from a search result and empties the search box.</summary>
    private void LeaveSearch(string key)
    {
        _keepSearchText = true;
        SearchText = "";
        Search.Query = "";
        _keepSearchText = false;
        if (Selected == key) Refresh(); else Selected = key;
    }

    [ObservableProperty] private IPage? _currentPage;

    /// <summary>Which sidebar item is selected: Today, Planner, Thoughts, Routines, Recurring, ToBuy, OneOffs, StatsSummary, TaskHistory, Settings or Search.</summary>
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
        if (key != "Search" && !_keepSearchText && SearchText.Length > 0)
        {
            // Picked something in the sidebar while searching: the search box empties.
            _keepSearchText = true;
            SearchText = "";
            Search.Query = "";
            _keepSearchText = false;
        }
        if (!_keepHighlight)
        {
            Lists.HighlightId = null;
            Thoughts.HighlightId = null;
        }
        IPage page = key switch
        {
            "Search" => Search,
            "Planner" => Planner,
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
