using LifeOrganiser.Core.Models;

namespace LifeOrganiser.Core.Services;

/// <summary>One card on the planner.</summary>
/// <param name="IsRepeat">A later repeat of a recurring task, worked out from its section (shown faded, can't be moved).</param>
/// <param name="IsDone">Ticked on that day (from the history).</param>
public sealed record PlannerItem(
    int TaskId,
    string Title,
    TaskKind Kind,
    string? SectionName,
    int? SectionIndex,
    int? DurationMinutes,
    bool IsRepeat,
    bool IsDone,
    int StepsDone = 0,
    int StepsTotal = 0);

public sealed record PlannerDay(DateOnly Date, IReadOnlyList<PlannerItem> Items)
{
    public int TotalMinutes => Items.Where(i => !i.IsDone).Sum(i => i.DurationMinutes ?? 0);
}

public sealed record PlannerWeek(
    DateOnly Start,
    IReadOnlyList<PlannerDay> Days,
    IReadOnlyList<PlannerItem> NotPlanned,
    int OverdueCount);

/// <summary>Works out which tasks fall on which day of a Monday-to-Sunday week. Pure, so it's tested directly.</summary>
public static class Planner
{
    /// <summary>The Monday on or before <paramref name="day"/>.</summary>
    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <param name="tasks">Open recurring tasks and one-offs (others are ignored).</param>
    /// <param name="ticks">Ticks from the history, so days that have passed show what was done.</param>
    public static PlannerWeek Build(DateOnly weekStart, DateOnly today, IEnumerable<TaskItem> tasks,
        IReadOnlyList<RecurringSection> sections, IEnumerable<Completion> ticks,
        IReadOnlyDictionary<int, List<TaskStep>>? steps = null)
    {
        var end = weekStart.AddDays(6);
        var perDay = Enumerable.Range(0, 7).Select(_ => new List<PlannerItem>()).ToArray();
        var notPlanned = new List<PlannerItem>();
        var overdue = 0;

        PlannerItem Item(TaskItem t, bool repeat)
        {
            var section = sections.FirstOrDefault(s => s.Id == t.SectionId);
            var index = section is null ? (int?)null : sections.ToList().IndexOf(section);
            var st = steps?.GetValueOrDefault(t.Id);
            return new PlannerItem(t.Id, t.Title, t.Kind, t.Kind == TaskKind.Recurring ? section?.Name : null,
                t.Kind == TaskKind.Recurring ? index : null, t.DurationMinutes, repeat, IsDone: false,
                st?.Count(x => x.IsDone) ?? 0, st?.Count ?? 0);
        }

        foreach (var t in tasks)
        {
            if (t.Kind == TaskKind.OneOff)
            {
                if (t.CompletedAt is not null) continue;
                if (t.NextDue is null) { notPlanned.Add(Item(t, false)); continue; }
                if (t.NextDue < today) { overdue++; continue; }
                if (t.NextDue >= weekStart && t.NextDue <= end) perDay[t.NextDue.Value.DayNumber - weekStart.DayNumber].Add(Item(t, false));
            }
            else if (t.Kind == TaskKind.Recurring && t.NextDue is DateOnly due)
            {
                if (due < today) overdue++;
                var section = sections.FirstOrDefault(s => s.Id == t.SectionId);
                // Overdue ones count as due today for working out the repeats after it.
                var day = due < today ? today : due;
                var first = true;
                while (day <= end)
                {
                    var isOverdueCopy = first && due < today;
                    if (day >= weekStart && !isOverdueCopy)
                        perDay[day.DayNumber - weekStart.DayNumber].Add(Item(t, repeat: !first));
                    var next = section is null ? Schedule.NextDue(t.Frequency, day) : Schedule.NextDue(section, day);
                    if (next <= day) break;
                    day = next;
                    first = false;
                }
            }
        }

        // Ticks from the history, on the day they were done, up to today.
        foreach (var c in ticks)
        {
            if (c.Kind is not (TaskKind.Recurring or TaskKind.OneOff)) continue;
            if (c.CompletedOn < weekStart || c.CompletedOn > end || c.CompletedOn > today) continue;
            var section = sections.FirstOrDefault(s => s.Id == c.SectionId);
            var index = section is null ? (int?)null : sections.ToList().IndexOf(section);
            perDay[c.CompletedOn.DayNumber - weekStart.DayNumber].Add(new PlannerItem(c.TaskId, c.TaskTitle, c.Kind,
                c.Kind == TaskKind.Recurring ? section?.Name ?? c.SectionName : null,
                c.Kind == TaskKind.Recurring ? index : null, c.DurationMinutes, IsRepeat: false, IsDone: true));
        }

        var days = perDay.Select((items, i) => new PlannerDay(weekStart.AddDays(i),
            items.OrderBy(x => x.IsDone ? 1 : 0)
                 .ThenBy(x => x.Kind == TaskKind.Recurring ? 0 : 1)
                 .ThenBy(x => x.SectionIndex ?? int.MaxValue)
                 .ThenBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase)
                 .ToList())).ToList();
        var undated = notPlanned.OrderBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        return new PlannerWeek(weekStart, days, undated, overdue);
    }
}
