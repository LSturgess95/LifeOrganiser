using LifeOrganiser.Core.Models;

namespace LifeOrganiser.Core.Services;

public enum StatsPeriod
{
    Last30Days = 0,
    Last3Months = 1,
    AllTime = 2,
}

/// <summary>A bar of the weekly chart: ticks in the week starting <see cref="WeekStart"/> (a Monday).</summary>
public sealed record WeekBar(DateOnly WeekStart, int OnTime, int Late)
{
    public int Total => OnTime + Late;
}

/// <summary>On-time rate of one section (or One-offs), counting only ticks that had a due day.</summary>
public sealed record GroupOnTime(string Name, int Percent, int Count);

/// <summary>A task that is often ticked after its due day.</summary>
public sealed record SlipRow(string Task, string Group, int LateCount, int Total, double AvgDaysLate);

public sealed record SummaryStats(
    string Headline,
    int Total,
    int ThisWeek,
    int LastWeek,
    int? OnTimePercent,
    double? AvgDaysLate,
    double? AvgOneOffDays,
    int CurrentStreak,
    int BestStreak,
    int TotalMinutes,
    IReadOnlyList<WeekBar> Weeks,
    IReadOnlyList<GroupOnTime> Groups,
    IReadOnlyList<SlipRow> Slips);

/// <summary>Something the Task history page can show: a section, One-offs, To buy or a routine.</summary>
public sealed record StatsGroup(string Key, string Name);

/// <summary>A single task the Task history page can show.</summary>
public sealed record StatsTask(int TaskId, string Name);

public sealed record TimelinePoint(double Fraction, bool Late, string Tip);

public sealed record TimelineRow(string Name, IReadOnlyList<TimelinePoint> Points);

public sealed record HistoryStats(
    string Title,
    string Summary,
    string RangeText,
    int Count,
    int? OnTimePercent,
    int OnTimeCount,
    int DueCount,
    int LateCount,
    double? AvgDaysLate,
    double? AvgGapDays,
    string? TargetText,
    DateOnly From,
    DateOnly To,
    IReadOnlyList<TimelineRow> Rows,
    IReadOnlyList<Completion> Recent);

/// <summary>
/// Turns the saved ticks into the numbers on the Statistics pages. Pure functions, no database,
/// so it's easy to test.
/// </summary>
public static class StatsCalculator
{
    public const int HistoryDays = 182;

    // ---------- Groups ----------

    public static string GroupKey(Completion c) => c.Kind switch
    {
        TaskKind.Recurring => $"s:{c.SectionId}",
        TaskKind.OneOff => "oneoff",
        TaskKind.ToBuy => "tobuy",
        _ => $"r:{(int)c.Routine}",
    };

    public static string GroupName(Completion c, IReadOnlyList<RecurringSection> sections) => c.Kind switch
    {
        TaskKind.Recurring => sections.FirstOrDefault(s => s.Id == c.SectionId)?.Name ?? c.SectionName ?? "Recurring",
        TaskKind.OneOff => "One-offs",
        TaskKind.ToBuy => "To buy",
        _ => $"{c.Routine} routine",
    };

    /// <summary>Current sections first (in their order), then any group that only appears in history.</summary>
    public static IReadOnlyList<StatsGroup> Groups(IReadOnlyList<Completion> all, IReadOnlyList<RecurringSection> sections)
    {
        var list = sections.Select(s => new StatsGroup($"s:{s.Id}", s.Name)).ToList();
        var order = new[] { "oneoff", "tobuy", "r:1", "r:2", "r:3" };
        foreach (var c in all.OrderBy(c => Array.IndexOf(order, GroupKey(c)) is var i && i < 0 ? -1 : i))
        {
            var key = GroupKey(c);
            if (list.All(g => g.Key != key)) list.Add(new StatsGroup(key, GroupName(c, sections)));
        }
        return list;
    }

    /// <summary>Every task with history, named "Section - Task", sorted by name.</summary>
    public static IReadOnlyList<StatsTask> Tasks(IReadOnlyList<Completion> all, IReadOnlyList<RecurringSection> sections) =>
        all.GroupBy(c => c.TaskId)
            .Select(g => g.OrderBy(c => c.CompletedAt).Last())
            .Select(c => new StatsTask(c.TaskId, $"{GroupName(c, sections)} - {c.TaskTitle}"))
            .OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    // ---------- Summary ----------

    public static DateOnly PeriodStart(StatsPeriod period, DateOnly today, IReadOnlyList<Completion> all) => period switch
    {
        StatsPeriod.Last30Days => today.AddDays(-29),
        StatsPeriod.Last3Months => today.AddMonths(-3).AddDays(1),
        _ => all.Count == 0 ? today : all.Min(c => c.CompletedOn),
    };

    public static SummaryStats Summary(IReadOnlyList<Completion> all, IReadOnlyList<RecurringSection> sections,
        StatsPeriod period, DateOnly today)
    {
        var from = PeriodStart(period, today, all);
        var inPeriod = all.Where(c => c.CompletedOn >= from && c.CompletedOn <= today).ToList();
        var due = inPeriod.Where(c => c.DaysLate is not null).ToList();
        var late = due.Where(c => c.IsLate).ToList();
        int? onTimePct = due.Count == 0 ? null : (int)Math.Round(100.0 * (due.Count - late.Count) / due.Count);
        double? avgLate = late.Count == 0 ? null : Math.Round(late.Average(c => c.DaysLate!.Value), 1);
        var finished = inPeriod.Where(c => c.Kind == TaskKind.OneOff && c.DaysToFinish is not null).ToList();
        double? avgOneOff = finished.Count == 0 ? null : Math.Round(finished.Average(c => c.DaysToFinish!.Value), 1);

        var monday = WeekStart(today);
        var thisWeek = all.Count(c => c.CompletedOn >= monday && c.CompletedOn <= today);
        var lastWeek = all.Count(c => c.CompletedOn >= monday.AddDays(-7) && c.CompletedOn < monday);

        var weeks = Enumerable.Range(0, 12).Select(i => monday.AddDays(-7 * (11 - i))).Select(start =>
        {
            var week = all.Where(c => c.CompletedOn >= start && c.CompletedOn < start.AddDays(7)).ToList();
            var l = week.Count(c => c.IsLate);
            return new WeekBar(start, week.Count - l, l);
        }).ToList();

        var groups = due.GroupBy(GroupKey)
            .Select(g => new GroupOnTime(GroupName(g.First(), sections),
                (int)Math.Round(100.0 * g.Count(c => !c.IsLate) / g.Count()), g.Count()))
            .OrderByDescending(g => g.Percent).ThenBy(g => g.Name)
            .ToList();

        var slips = inPeriod.GroupBy(c => c.TaskId)
            .Select(g =>
            {
                var lates = g.Where(c => c.IsLate).ToList();
                var last = g.OrderBy(c => c.CompletedAt).Last();
                return new SlipRow(last.TaskTitle, GroupName(last, sections), lates.Count, g.Count(),
                    lates.Count == 0 ? 0 : Math.Round(lates.Average(c => c.DaysLate!.Value), 1));
            })
            .Where(s => s.LateCount > 0)
            .OrderByDescending(s => s.LateCount).ThenByDescending(s => s.AvgDaysLate).ThenBy(s => s.Task)
            .Take(5)
            .ToList();

        var days = all.Select(c => c.CompletedOn).ToHashSet();
        var streak = CurrentStreak(days, today);
        var best = BestStreak(days.Where(d => d >= from && d <= today));

        return new SummaryStats(
            Headline(period, inPeriod.Count, onTimePct, from),
            inPeriod.Count, thisWeek, lastWeek, onTimePct, avgLate, avgOneOff, streak, best,
            inPeriod.Sum(c => c.DurationMinutes ?? 0), weeks, groups, slips);
    }

    private static string Headline(StatsPeriod period, int total, int? onTimePct, DateOnly from)
    {
        var when = period switch
        {
            StatsPeriod.Last30Days => "Last 30 days",
            StatsPeriod.Last3Months => "Last 3 months",
            _ => $"Since {from:d MMM yyyy}",
        };
        if (total == 0) return $"{when}: nothing ticked off yet. Tick a task and it will show up here.";
        var tasks = total == 1 ? "1 task" : $"{total} tasks";
        if (onTimePct is not int p) return $"{when}: you ticked off {tasks}.";
        var tens = (int)Math.Round(p / 10.0);
        var share = tens switch { 10 => "all or nearly all were on time", 0 => "most were late", _ => $"{tens} in 10 were on time" };
        return $"{when}: you ticked off {tasks}, and {share}.";
    }

    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>Days in a row with at least one tick, ending today (or yesterday, if nothing is ticked yet today).</summary>
    public static int CurrentStreak(IReadOnlySet<DateOnly> days, DateOnly today)
    {
        var d = days.Contains(today) ? today : today.AddDays(-1);
        var n = 0;
        while (days.Contains(d)) { n++; d = d.AddDays(-1); }
        return n;
    }

    public static int BestStreak(IEnumerable<DateOnly> days)
    {
        int best = 0, run = 0;
        DateOnly? prev = null;
        foreach (var d in days.Distinct().Order())
        {
            run = prev is DateOnly p && d.DayNumber == p.DayNumber + 1 ? run + 1 : 1;
            best = Math.Max(best, run);
            prev = d;
        }
        return best;
    }

    // ---------- Task history ----------

    /// <summary>History for a group (<paramref name="groupKey"/>) or one task (<paramref name="taskId"/>), last 6 months.</summary>
    public static HistoryStats History(IReadOnlyList<Completion> all, IReadOnlyList<RecurringSection> sections,
        string? groupKey, int? taskId, DateOnly today)
    {
        var windowStart = today.AddDays(-HistoryDays);
        var chosen = all
            .Where(c => taskId is int id ? c.TaskId == id : GroupKey(c) == groupKey)
            .Where(c => c.CompletedOn >= windowStart && c.CompletedOn <= today)
            .OrderBy(c => c.CompletedAt)
            .ToList();

        string title;
        if (taskId is not null)
            title = chosen.LastOrDefault()?.TaskTitle ?? all.LastOrDefault(c => c.TaskId == taskId)?.TaskTitle ?? "This task";
        else
            title = sections.FirstOrDefault(s => $"s:{s.Id}" == groupKey)?.Name
                    ?? all.Where(c => GroupKey(c) == groupKey).Select(c => GroupName(c, sections)).FirstOrDefault()
                    ?? "This section";

        var first = chosen.Count == 0 ? today : chosen[0].CompletedOn;
        var from = first > windowStart ? first : windowStart;
        if (today.DayNumber - from.DayNumber < 28) from = today.AddDays(-28);
        var span = Math.Max(1, today.DayNumber - from.DayNumber);
        var rangeText = chosen.Count > 0 && first > windowStart ? $"since {first:d MMM}" : "in the last 6 months";

        var due = chosen.Where(c => c.DaysLate is not null).ToList();
        var late = due.Where(c => c.IsLate).ToList();
        int? onTimePct = due.Count == 0 ? null : (int)Math.Round(100.0 * (due.Count - late.Count) / due.Count);
        double? avgLate = late.Count == 0 ? null : Math.Round(late.Average(c => c.DaysLate!.Value), 1);

        var gaps = new List<int>();
        foreach (var g in chosen.GroupBy(c => c.TaskId))
        {
            var ds = g.Select(c => c.CompletedOn).Order().ToList();
            for (var i = 1; i < ds.Count; i++) gaps.Add(ds[i].DayNumber - ds[i - 1].DayNumber);
        }
        double? avgGap = gaps.Count == 0 ? null : Math.Round(gaps.Average(), 1);
        var target = chosen.LastOrDefault(c => c.RepeatText is not null)?.RepeatText?.ToLowerInvariant();

        var rows = chosen.GroupBy(c => c.TaskId)
            .Select(g => new TimelineRow(g.Last().TaskTitle, g.Select(c => new TimelinePoint(
                Math.Clamp((c.CompletedOn.DayNumber - from.DayNumber) / (double)span, 0, 1),
                c.IsLate,
                $"{c.CompletedOn:ddd d MMM}: {ResultText(c)}")).ToList()))
            .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        string summary;
        if (chosen.Count == 0) summary = $"{title}: nothing ticked off in the last 6 months yet.";
        else
        {
            var times = chosen.Count == 1 ? "once" : $"{chosen.Count} times";
            var verdict = onTimePct switch
            {
                null => "",
                >= 75 => " Mostly on time.",
                >= 50 => " On time about half the time.",
                _ => " It often slips past its due day.",
            };
            summary = $"{title}: done {times} {rangeText}.{verdict}";
        }

        return new HistoryStats(title, summary, rangeText, chosen.Count, onTimePct, due.Count - late.Count, due.Count,
            late.Count, avgLate, avgGap, target, from, today, rows,
            chosen.OrderByDescending(c => c.CompletedAt).Take(10).ToList());
    }

    /// <summary>"On time", "2 days late", "1 day early" or "Done" (no due day).</summary>
    public static string ResultText(Completion c) => c.DaysLate switch
    {
        null => "Done",
        0 => "On time",
        1 => "1 day late",
        > 1 => $"{c.DaysLate} days late",
        -1 => "1 day early",
        _ => $"{-c.DaysLate} days early",
    };
}
