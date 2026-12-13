using LifeOrganiser.Core.Data;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;

namespace LifeOrganiser.Core.Tests;

public class TaskServiceTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"lifeorganiser-test-{Guid.NewGuid():N}.db");
    private DateTime _now = new(2026, 12, 12, 19, 0, 0); // Saturday evening
    private readonly TaskService _svc;

    public TaskServiceTests()
    {
        _svc = new TaskService(() => new LifeOrganiserDb(_path), () => _now);
        _svc.EnsureDatabase();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    private TaskItem Single(string title) =>
        _svc.GetByKind(TaskKind.Recurring, true).Concat(_svc.GetByKind(TaskKind.OneOff, true)).Single(t => t.Title == title);

    [Fact]
    public void Ticking_a_weekly_task_schedules_next_week_and_undo_restores_it()
    {
        _svc.Add(QuickParser.Parse("ironing weekly 15m", _svc.Today));
        var id = Single("Ironing").Id;

        _svc.Complete(id);
        Assert.Equal(new DateOnly(2026, 12, 19), Single("Ironing").NextDue);
        Assert.Contains(_svc.GetToday().DueToday, t => t.Id == id); // still visible, shown done

        _svc.Uncomplete(id);
        Assert.Equal(new DateOnly(2026, 12, 12), Single("Ironing").NextDue);
    }

    [Fact]
    public void Overdue_and_due_today_are_split()
    {
        _svc.Add(QuickParser.Parse("shave weekly 5m", _svc.Today));
        _now = _now.AddDays(2);
        _svc.Add(QuickParser.Parse("clean fryer weekly 5m", _svc.Today));

        var today = _svc.GetToday();
        Assert.Single(today.Overdue, t => t.Title == "Shave");
        Assert.Single(today.DueToday, t => t.Title == "Clean fryer");
    }

    [Fact]
    public void Quick_wins_fit_the_time_available()
    {
        _svc.Add(QuickParser.Parse("fix seal 30m", _svc.Today) with { Due = null });
        _svc.Add(QuickParser.Parse("weeds 60m", _svc.Today) with { Due = null });
        Assert.Equal(new[] { "Fix seal" }, _svc.GetQuickWins(30).Select(t => t.Title));
        Assert.Equal(2, _svc.GetQuickWins(60).Count);
    }

    [Fact]
    public void Evening_routine_shows_in_the_evening_and_resets_daily()
    {
        _svc.AddRoutineStep(Routine.Evening, "Lock doors");
        var step = _svc.GetToday().RoutineSteps.Single();
        _svc.Complete(step.Id);
        Assert.Equal(_svc.Today, _svc.GetToday().RoutineSteps.Single().LastDoneOn);

        _now = _now.AddDays(1);
        Assert.NotEqual(_svc.Today, _svc.GetToday().RoutineSteps.Single().LastDoneOn);
    }

    [Fact]
    public void Thought_can_become_a_to_buy_item()
    {
        _svc.Add(QuickParser.Parse("idea: new bin bags", _svc.Today));
        var thought = _svc.GetThoughts(ThoughtStatus.New).Single();
        _svc.ConvertThought(thought.Id, EntryKind.ToBuy);
        Assert.Empty(_svc.GetThoughts(ThoughtStatus.New));
        Assert.Single(_svc.GetByKind(TaskKind.ToBuy), t => t.Title == "New bin bags");
    }
}

public class SchemaUpgradeTests
{
    [Fact]
    public void Old_database_without_notes_column_gets_it_added()
    {
        var path = Path.Combine(Path.GetTempPath(), $"lifeorganiser-old-{Guid.NewGuid():N}.db");
        try
        {
            // Simulate a v0.1 database: create it, then drop the Notes column.
            var svc = new TaskService(() => new LifeOrganiserDb(path));
            svc.EnsureDatabase();
            using (var db = new LifeOrganiserDb(path))
            {
                Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlRaw(db.Database, "ALTER TABLE Tasks DROP COLUMN Notes;");
            }

            svc.EnsureDatabase();
            svc.Add(QuickParser.Parse("buy mouse", svc.Today));
            var id = svc.GetByKind(TaskKind.ToBuy).Single().Id;
            svc.SetNotes(id, "  https://example.com/mouse  ");
            Assert.Equal("https://example.com/mouse", svc.GetByKind(TaskKind.ToBuy).Single().Notes);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }
}
