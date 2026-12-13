using LifeOrganiser.Core.Data;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;

namespace LifeOrganiser.Core.Tests;

public class SearchTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"lifeorganiser-search-{Guid.NewGuid():N}.db");
    private readonly TaskService _svc;

    public SearchTests()
    {
        _svc = new TaskService(() => new LifeOrganiserDb(_path), () => new DateTime(2026, 12, 12, 19, 0, 0));
        _svc.EnsureDatabase();
        _svc.Add(_svc.Parse("clean oven monthly 30m", EntryKind.Thought));
        _svc.Add(_svc.Parse("book oven repair", EntryKind.OneOff));
        _svc.Add(_svc.Parse("buy baking tray", EntryKind.Thought));
        _svc.Add(_svc.Parse("is the oven light broken?", EntryKind.Thought));
        _svc.AddRoutineStep(Routine.Evening, "Wipe hob and oven door");
        _svc.Add(_svc.Parse("fix gate", EntryKind.OneOff));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    private TaskItem Task(string title) => _svc.Search(title, true).Tasks.Single(t => t.Title == title);

    [Fact]
    public void Finds_every_kind_ignoring_case()
    {
        var r = _svc.Search("OVEN", includeDone: false);
        Assert.Equal(new[] { "Clean oven", "Wipe hob and oven door", "Book oven repair" }, r.Tasks.Select(t => t.Title));
        Assert.Equal("Is the oven light broken?", Assert.Single(r.Thoughts).Text);
    }

    [Fact]
    public void Finds_to_buy_items_by_their_notes()
    {
        var tray = Task("Buy baking tray");
        _svc.SetNotes(tray.Id, "must fit the oven, 40 cm max");
        Assert.Contains(_svc.Search("40 cm", false).Tasks, t => t.Id == tray.Id);
    }

    [Fact]
    public void Done_one_offs_and_dismissed_thoughts_only_show_when_asked()
    {
        _svc.Complete(Task("Book oven repair").Id);
        var thought = _svc.Search("light", false).Thoughts.Single();
        _svc.SetThoughtStatus(thought.Id, ThoughtStatus.Dismissed);

        var hidden = _svc.Search("oven", false);
        Assert.DoesNotContain(hidden.Tasks, t => t.Title == "Book oven repair");
        Assert.Empty(hidden.Thoughts);

        var shown = _svc.Search("oven", true);
        Assert.Equal("Book oven repair", shown.Tasks[^1].Title); // done items go last
        Assert.Single(shown.Thoughts);
    }

    [Fact]
    public void Percent_and_underscore_are_ordinary_characters()
    {
        _svc.Add(_svc.Parse("save 10% of pay", EntryKind.OneOff));
        Assert.Single(_svc.Search("10%", false).Tasks);
        Assert.DoesNotContain(_svc.Search("%", false).Tasks, t => t.Title != "Save 10% of pay");
        Assert.Empty(_svc.Search("_", false).Tasks);
    }

    [Fact]
    public void Blank_search_finds_nothing()
    {
        var r = _svc.Search("   ", true);
        Assert.Empty(r.Tasks);
        Assert.Empty(r.Thoughts);
    }

    [Fact]
    public void History_ids_come_from_ticks()
    {
        var id = Task("Clean oven").Id;
        Assert.DoesNotContain(id, _svc.TaskIdsWithHistory());
        _svc.Complete(id);
        Assert.Contains(id, _svc.TaskIdsWithHistory());
    }

    [Theory]
    [InlineData("Clean oven", "OV", "Clean ", "ov", "en")]
    [InlineData("Oven", "oven", "", "Oven", "")]
    public void Splits_text_around_the_match(string text, string query, string before, string hit, string after) =>
        Assert.Equal(new TextMatch(before, hit, after), SearchText.Find(text, query));

    [Fact]
    public void No_match_gives_null() => Assert.Null(SearchText.Find("Fix gate", "oven"));
}
