using LifeOrganiser.Core.Data;
using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;

namespace LifeOrganiser.Core.Tests;

public class StepTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"lifeorganiser-steps-{Guid.NewGuid():N}.db");
    private DateTime _now = new(2026, 12, 14, 10, 0, 0);
    private readonly TaskService _svc;
    private readonly int _id;

    public StepTests()
    {
        _svc = new TaskService(() => new LifeOrganiserDb(_path), () => _now);
        _svc.EnsureDatabase();
        _svc.Add(_svc.Parse("paint the hallway", EntryKind.OneOff));
        _id = Task.Id;
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    private TaskItem Task => _svc.GetByKind(TaskKind.OneOff, true).Single(t => t.Title == "Paint the hallway");
    private IReadOnlyList<TaskStep> Steps => _svc.GetSteps(_id);
    private void Later() => _now = _now.AddMinutes(1);

    private void AddThree()
    {
        _svc.AddStep(_id, "buy paint 30m");
        _svc.AddStep(_id, "first coat 2h");
        _svc.AddStep(_id, "second coat");
    }

    [Fact]
    public void Steps_keep_their_order_and_times_add_up()
    {
        AddThree();
        Assert.Equal(new[] { "Buy paint", "First coat", "Second coat" }, Steps.Select(s => s.Title));
        Assert.Equal(new int?[] { 30, 120, null }, Steps.Select(s => s.DurationMinutes));
        Assert.Equal(150, Task.DurationMinutes);
    }

    [Fact]
    public void Ticking_the_last_step_ticks_the_task_and_unticking_a_step_reopens_it()
    {
        AddThree();
        foreach (var s in Steps) { Later(); _svc.SetStepDone(s.Id, true); }
        Assert.NotNull(Task.CompletedAt);
        Assert.Single(_svc.GetCompletions());

        Later();
        _svc.SetStepDone(Steps[1].Id, false);
        Assert.Null(Task.CompletedAt);
        Assert.Empty(_svc.GetCompletions());
        Assert.Equal(new[] { true, false, true }, Steps.Select(s => s.IsDone));
    }

    [Fact]
    public void Ticking_the_task_ticks_the_steps_left_and_unticking_puts_them_back()
    {
        AddThree();
        _svc.SetStepDone(Steps[0].Id, true);
        Later();
        _svc.Complete(_id);
        Assert.All(Steps, s => Assert.True(s.IsDone));

        Later();
        _svc.Uncomplete(_id);
        Assert.Equal(new[] { true, false, false }, Steps.Select(s => s.IsDone));
    }

    [Fact]
    public void Unticking_a_task_finished_by_its_last_step_unticks_that_step()
    {
        AddThree();
        foreach (var s in Steps) { Later(); _svc.SetStepDone(s.Id, true); }
        Later();
        _svc.Uncomplete(_id);
        Assert.Null(Task.CompletedAt);
        Assert.Equal(new[] { true, true, false }, Steps.Select(s => s.IsDone));
    }

    [Fact]
    public void Editing_steps_keeps_ticks_on_matching_names()
    {
        AddThree();
        _svc.SetStepDone(Steps[1].Id, true);
        _svc.SetSteps(_id, new[] { "Sand walls 1h", "first coat", "", "Second coat 2h" });
        Assert.Equal(new[] { "Sand walls", "First coat", "Second coat" }, Steps.Select(s => s.Title));
        Assert.Equal(new[] { false, true, false }, Steps.Select(s => s.IsDone));
        Assert.Equal(new int?[] { 60, 120, 120 }, Steps.Select(s => s.DurationMinutes));
        Assert.Equal(300, Task.DurationMinutes);
    }

    [Fact]
    public void Step_text_round_trips_through_the_edit_box()
    {
        _svc.AddStep(_id, "first coat 2h");
        _svc.AddStep(_id, "buy hinges 10m");
        Assert.Equal(new[] { "First coat 2h", "Buy hinges 10m" }, Steps.Select(TaskService.StepAsText));
    }

    [Fact]
    public void Deleting_a_task_deletes_its_steps_and_search_finds_steps()
    {
        AddThree();
        Assert.Contains(_svc.Search("first coat", false).Tasks, t => t.Id == _id);
        _svc.Delete(_id);
        Assert.Empty(_svc.GetSteps(_id));
    }
}
