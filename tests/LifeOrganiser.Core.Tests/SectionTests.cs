using LifeOrganiser.Core.Data;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;

namespace LifeOrganiser.Core.Tests;

public class SectionTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"lifeorganiser-sections-{Guid.NewGuid():N}.db");
    private readonly DateTime _now = new(2026, 12, 13, 9, 0, 0);
    private readonly TaskService _svc;

    public SectionTests()
    {
        _svc = new TaskService(() => new LifeOrganiserDb(_path), () => _now);
        _svc.EnsureDatabase();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    [Fact]
    public void Weekly_and_monthly_tasks_land_in_their_sections()
    {
        _svc.Add(_svc.Parse("shave weekly 5m", EntryKind.Thought));
        _svc.Add(_svc.Parse("clean microwave monthly 5m", EntryKind.Thought));
        var sections = _svc.GetSections();
        Assert.Equal(new[] { "Weekly", "Monthly" }, sections.Select(s => s.Name));
        Assert.All(_svc.GetByKind(TaskKind.Recurring), t => Assert.NotNull(t.SectionId));
    }

    [Fact]
    public void Custom_section_repeats_on_its_own_interval()
    {
        var selfCare = _svc.AddSection("Self Care", 3, IntervalUnit.Days);
        var msg = _svc.Add(_svc.Parse("self care moisturise 5m", EntryKind.Thought));
        Assert.Equal("Added to Self Care", msg);

        var task = _svc.GetByKind(TaskKind.Recurring).Single();
        Assert.Equal("Moisturise", task.Title);
        Assert.Equal(selfCare.Id, task.SectionId);
        Assert.Equal(new DateOnly(2026, 12, 13), task.NextDue);

        _svc.Complete(task.Id);
        Assert.Equal(new DateOnly(2026, 12, 16), _svc.GetByKind(TaskKind.Recurring).Single().NextDue);
    }

    [Fact]
    public void Every_three_months_uses_calendar_months()
    {
        var s = _svc.AddSection("Quarterly", 3, IntervalUnit.Months);
        Assert.Equal(new DateOnly(2027, 3, 13), Schedule.NextDue(s, new DateOnly(2026, 12, 13)));
        Assert.Equal("Every 3 months", s.EveryText);
    }

    [Fact]
    public void Section_name_only_counts_at_the_start()
    {
        _svc.AddSection("Home", 1, IntervalUnit.Weeks);
        var e = _svc.Parse("tidy home", EntryKind.OneOff);
        Assert.Null(e.SectionName);
        Assert.Equal(EntryKind.OneOff, e.Kind);
    }

    [Fact]
    public void Weekly_keyword_still_works_after_renaming_the_section()
    {
        _svc.Add(_svc.Parse("shave weekly 5m", EntryKind.Thought));
        var weekly = _svc.GetSections().Single();
        _svc.UpdateSection(weekly.Id, "Every week", 1, IntervalUnit.Weeks);

        _svc.Add(_svc.Parse("iron shirts weekly", EntryKind.Thought));
        Assert.Single(_svc.GetSections());
        Assert.All(_svc.GetByKind(TaskKind.Recurring), t => Assert.Equal(weekly.Id, t.SectionId));
    }

    [Fact]
    public void Deleting_a_section_can_move_or_delete_its_tasks()
    {
        var a = _svc.AddSection("A", 2, IntervalUnit.Days);
        var b = _svc.AddSection("B", 1, IntervalUnit.Weeks);
        _svc.Add(_svc.Parse("a one", EntryKind.Thought));
        _svc.Add(_svc.Parse("b one", EntryKind.Thought));

        _svc.DeleteSection(a.Id, moveTasksTo: b.Id);
        Assert.Equal(2, _svc.CountTasksInSection(b.Id));

        _svc.DeleteSection(b.Id, moveTasksTo: null);
        Assert.Empty(_svc.GetByKind(TaskKind.Recurring));
        Assert.Empty(_svc.GetSections());
    }

    [Fact]
    public void Database_from_before_sections_is_upgraded()
    {
        // Simulate the first version: no sections, no history, no SectionId / TimesPushed columns.
        using (var db = new LifeOrganiserDb(_path))
        {
            Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlRaw(db.Database,
                "DROP TABLE RecurringSections; DROP TABLE Completions; " +
                "ALTER TABLE Tasks DROP COLUMN SectionId; ALTER TABLE Tasks DROP COLUMN TimesPushed; " +
                "INSERT INTO Tasks (Title, Kind, Frequency, Routine, NextDue, PreviousDue, LastDoneOn, SortOrder, CreatedAt) " +
                "VALUES ('Clean microwave', 1, 3, 0, '2027-01-10', '2026-12-08', '2026-12-10', 0, '2026-12-01');");
        }

        _svc.EnsureDatabase();
        var task = _svc.GetByKind(TaskKind.Recurring).Single();
        Assert.Equal("Monthly", _svc.GetSections().Single(s => s.Id == task.SectionId).Name);

        // Its last tick is copied into history once.
        var c = Assert.Single(_svc.GetCompletions());
        Assert.True(c.IsBackfilled);
        Assert.Equal(2, c.DaysLate);
        Assert.Equal("Monthly", c.SectionName);
        _svc.EnsureDatabase();
        Assert.Single(_svc.GetCompletions());
    }
}
