using LifeOrganiser.Core.Data;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;

namespace LifeOrganiser.Core.Tests;

public class StatsTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"lifeorganiser-stats-{Guid.NewGuid():N}.db");
    private DateTime _now = new(2026, 12, 12, 19, 0, 0); // Saturday evening
    private readonly TaskService _svc;

    public StatsTests()
    {
        _svc = new TaskService(() => new LifeOrganiserDb(_path), () => _now);
        _svc.EnsureDatabase();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    private TaskItem Task(string title) =>
        _svc.GetByKind(TaskKind.Recurring, true).Concat(_svc.GetByKind(TaskKind.OneOff, true)).Single(t => t.Title == title);

    [Fact]
    public void Ticking_saves_history_with_days_late_and_untick_removes_it()
    {
        _svc.Add(QuickParser.Parse("ironing weekly 15m", _svc.Today)); // due today, 12 Dec
        var id = Task("Ironing").Id;
        _now = _now.AddDays(3);                                         // ticked 3 days late

        _svc.Complete(id);
        var c = Assert.Single(_svc.GetCompletions());
        Assert.Equal(3, c.DaysLate);
        Assert.Equal("Weekly", c.SectionName);
        Assert.Equal(15, c.DurationMinutes);
        Assert.Equal(7, c.RepeatDays);

        _svc.Uncomplete(id);
        Assert.Empty(_svc.GetCompletions());
    }

    [Fact]
    public void One_off_records_days_to_finish_and_times_pushed()
    {
        _svc.Add(QuickParser.Parse("book dentist today", _svc.Today));
        var id = Task("Book dentist").Id;
        _svc.PushToTomorrow(id);
        _now = _now.AddDays(2);
        _svc.PushToTomorrow(id);
        _now = _now.AddDays(1);

        _svc.Complete(id);
        var c = Assert.Single(_svc.GetCompletions());
        Assert.Equal(3, c.DaysToFinish);
        Assert.Equal(2, c.TimesPushed);
        Assert.Equal(0, c.DaysLate);
        Assert.Equal(0, Task("Book dentist").TimesPushed);

        _svc.Uncomplete(id);
        Assert.Equal(2, Task("Book dentist").TimesPushed);
    }

    [Fact]
    public void Ticking_twice_in_a_day_saves_one_row()
    {
        _svc.Add(QuickParser.Parse("shave weekly", _svc.Today));
        var id = Task("Shave").Id;
        _svc.Complete(id);
        _svc.Complete(id);
        Assert.Single(_svc.GetCompletions());
    }

    [Fact]
    public void History_survives_deleting_the_task()
    {
        _svc.Add(QuickParser.Parse("shave weekly", _svc.Today));
        var id = Task("Shave").Id;
        _svc.Complete(id);
        _svc.Delete(id);
        Assert.Equal("Shave", Assert.Single(_svc.GetCompletions()).TaskTitle);
    }

    private static Completion C(string title, int taskId, DateOnly on, int? late, int sectionId = 1) => new()
    {
        TaskId = taskId, TaskTitle = title, Kind = TaskKind.Recurring, SectionId = sectionId, SectionName = "Weekly",
        RepeatText = "Every week", CompletedOn = on, CompletedAt = on.ToDateTime(new TimeOnly(9, 0)),
        DaysLate = late, DurationMinutes = 10,
    };

    [Fact]
    public void Summary_counts_on_time_late_and_streaks()
    {
        var today = new DateOnly(2026, 12, 12);
        var all = new List<Completion>
        {
            C("Ironing", 1, today, 0),
            C("Ironing", 1, today.AddDays(-1), 2),
            C("Shave", 2, today.AddDays(-2), 4),
            C("Shave", 2, today.AddDays(-5), -1),
        };
        var sections = new List<RecurringSection> { new() { Id = 1, Name = "Weekly" } };

        var s = StatsCalculator.Summary(all, sections, StatsPeriod.Last30Days, today);
        Assert.Equal(4, s.Total);
        Assert.Equal(50, s.OnTimePercent);
        Assert.Equal(3, s.AvgDaysLate);
        Assert.Equal(3, s.CurrentStreak);
        Assert.Equal(40, s.TotalMinutes);
        Assert.Equal(2, s.Slips.Count);
        Assert.Contains("5 in 10 were on time", s.Headline);
        Assert.Equal(4, s.Weeks.Sum(w => w.Total));
    }

    [Fact]
    public void History_filters_by_task_and_measures_gaps()
    {
        var today = new DateOnly(2026, 12, 12);
        var all = new List<Completion>
        {
            C("Ironing", 1, today.AddDays(-14), 0),
            C("Ironing", 1, today.AddDays(-7), 0),
            C("Ironing", 1, today, 1),
            C("Shave", 2, today, 0),
        };
        var h = StatsCalculator.History(all, [], null, 1, today);
        Assert.Equal(3, h.Count);
        Assert.Equal(7, h.AvgGapDays);
        Assert.Equal(67, h.OnTimePercent);
        Assert.Single(h.Rows);
        Assert.Equal("every week", h.TargetText);

        var section = StatsCalculator.History(all, [], "s:1", null, today);
        Assert.Equal(4, section.Count);
        Assert.Equal(2, section.Rows.Count);
    }
}
