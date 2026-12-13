using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;

namespace LifeOrganiser.Core.Tests;

public class PlannerTests
{
    private static readonly DateOnly Mon = new(2026, 12, 14);
    private static readonly RecurringSection Weekly = new() { Id = 1, Name = "Weekly", IntervalCount = 1, IntervalUnit = IntervalUnit.Weeks };
    private static readonly RecurringSection SelfCare = new() { Id = 2, Name = "Self Care", IntervalCount = 3, IntervalUnit = IntervalUnit.Days };
    private static readonly RecurringSection[] Sections = { Weekly, SelfCare };

    private static TaskItem Recurring(int id, string title, RecurringSection s, DateOnly due) =>
        new() { Id = id, Title = title, Kind = TaskKind.Recurring, SectionId = s.Id, NextDue = due };

    private static TaskItem OneOff(int id, string title, DateOnly? due) =>
        new() { Id = id, Title = title, Kind = TaskKind.OneOff, NextDue = due };

    private static string[] Titles(PlannerWeek w, int day) => w.Days[day].Items.Select(i => i.Title + (i.IsRepeat ? " (repeat)" : "") + (i.IsDone ? " (done)" : "")).ToArray();

    [Fact]
    public void Week_starts_on_monday() =>
        Assert.Equal(Mon, Planner.WeekStart(new DateOnly(2026, 12, 20)));

    [Fact]
    public void Recurring_tasks_show_on_their_due_day_then_repeat()
    {
        var w = Planner.Build(Mon, Mon, new[] { Recurring(1, "Moisturise", SelfCare, Mon.AddDays(1)) }, Sections, []);
        Assert.Equal(new[] { "Moisturise" }, Titles(w, 1));
        Assert.Equal(new[] { "Moisturise (repeat)" }, Titles(w, 4));
        Assert.Empty(Titles(w, 2));
        Assert.Equal(2, w.Days.Sum(d => d.Items.Count));
    }

    [Fact]
    public void One_offs_go_on_their_day_or_in_not_planned()
    {
        var w = Planner.Build(Mon, Mon, new[] { OneOff(1, "Call plumber", Mon.AddDays(2)), OneOff(2, "Fix gate", null) }, Sections, []);
        Assert.Equal(new[] { "Call plumber" }, Titles(w, 2));
        Assert.Equal("Fix gate", Assert.Single(w.NotPlanned).Title);
    }

    [Fact]
    public void Overdue_tasks_are_counted_but_their_repeats_still_show()
    {
        var w = Planner.Build(Mon, Mon.AddDays(2), new[]
        {
            Recurring(1, "Moisturise", SelfCare, Mon), // 2 days overdue on Wednesday
            OneOff(2, "Book dentist", Mon.AddDays(1)),
        }, Sections, []);
        Assert.Equal(2, w.OverdueCount);
        Assert.Empty(Titles(w, 0));
        Assert.Equal(new[] { "Moisturise (repeat)" }, Titles(w, 5)); // 3 days after today
    }

    [Fact]
    public void Ticks_show_on_the_day_they_were_done_and_dont_count_towards_the_total()
    {
        var tick = new Completion { TaskId = 9, TaskTitle = "Ironing", Kind = TaskKind.Recurring, SectionId = 1, CompletedOn = Mon, DurationMinutes = 15 };
        var w = Planner.Build(Mon, Mon.AddDays(1), new[] { Recurring(9, "Ironing", Weekly, Mon.AddDays(7)) }, Sections, new[] { tick });
        Assert.Equal(new[] { "Ironing (done)" }, Titles(w, 0));
        Assert.Equal(0, w.Days[0].TotalMinutes);
    }

    [Fact]
    public void Day_totals_add_up_open_tasks()
    {
        var a = OneOff(1, "A", Mon); a.DurationMinutes = 20;
        var b = Recurring(2, "B", Weekly, Mon); b.DurationMinutes = 15;
        var w = Planner.Build(Mon, Mon, new[] { a, b }, Sections, []);
        Assert.Equal(35, w.Days[0].TotalMinutes);
        Assert.Equal(new[] { "B", "A" }, Titles(w, 0)); // recurring first
    }

    [Fact]
    public void A_future_week_shows_repeats_from_the_next_due_day()
    {
        var w = Planner.Build(Mon.AddDays(7), Mon, new[] { Recurring(1, "Ironing", Weekly, Mon.AddDays(2)) }, Sections, []);
        Assert.Equal(new[] { "Ironing (repeat)" }, Titles(w, 2));
    }
}
