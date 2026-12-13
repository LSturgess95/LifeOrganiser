using LifeOrganiser.Core.Models;

namespace LifeOrganiser.Core.Services;

public static class Schedule
{
    /// <summary>When a recurring task is next due, counted from the day it was done.</summary>
    public static DateOnly NextDue(Frequency frequency, DateOnly doneOn) => frequency switch
    {
        Frequency.Daily => doneOn.AddDays(1),
        Frequency.Weekly => doneOn.AddDays(7),
        Frequency.Monthly => doneOn.AddMonths(1),
        _ => doneOn,
    };

    /// <summary>When a task in this section is next due, counted from the day it was done.</summary>
    public static DateOnly NextDue(RecurringSection section, DateOnly doneOn)
    {
        var n = Math.Max(1, section.IntervalCount);
        return section.IntervalUnit switch
        {
            IntervalUnit.Days => doneOn.AddDays(n),
            IntervalUnit.Weeks => doneOn.AddDays(7 * n),
            _ => doneOn.AddMonths(n),
        };
    }

    public static int PeriodDays(RecurringSection section)
    {
        var n = Math.Max(1, section.IntervalCount);
        return section.IntervalUnit switch
        {
            IntervalUnit.Days => n,
            IntervalUnit.Weeks => 7 * n,
            _ => 30 * n,
        };
    }

    /// <summary>The section an old-style frequency maps to, e.g. Weekly = every 1 week.</summary>
    public static (string Name, int Count, IntervalUnit Unit) DefaultSectionFor(Frequency frequency) => frequency switch
    {
        Frequency.Daily => ("Daily", 1, IntervalUnit.Days),
        Frequency.Monthly => ("Monthly", 1, IntervalUnit.Months),
        _ => ("Weekly", 1, IntervalUnit.Weeks),
    };

    public static int PeriodDays(Frequency frequency) => frequency switch
    {
        Frequency.Daily => 1,
        Frequency.Weekly => 7,
        Frequency.Monthly => 30,
        _ => 1,
    };

    /// <summary>
    /// Which routine to show for a time of day, and whether it is "now" or coming up later.
    /// Morning before 12:00, Evening 17:00-21:00, Bedtime from 21:00 until 04:00.
    /// In the afternoon the Evening routine is shown as coming up.
    /// </summary>
    public static (Routine Routine, bool IsNow) RoutineFor(TimeOnly time) => time.Hour switch
    {
        < 4 => (Routine.Bedtime, true),
        < 12 => (Routine.Morning, true),
        < 17 => (Routine.Evening, false),
        < 21 => (Routine.Evening, true),
        _ => (Routine.Bedtime, true),
    };

    /// <summary>Plain-English due text, e.g. "Due today", "2 days overdue", "in 5 days".</summary>
    public static string DueText(DateOnly? due, DateOnly today)
    {
        if (due is null) return "";
        var days = due.Value.DayNumber - today.DayNumber;
        return days switch
        {
            0 => "Due today",
            1 => "Tomorrow",
            -1 => "1 day overdue",
            < 0 => $"{-days} days overdue",
            _ => $"in {days} days",
        };
    }

    public static string DurationText(int? minutes) => minutes switch
    {
        null => "",
        < 60 => $"{minutes} min",
        _ when minutes % 60 == 0 => $"{minutes / 60} h",
        _ => $"{minutes / 60} h {minutes % 60} min",
    };
}
