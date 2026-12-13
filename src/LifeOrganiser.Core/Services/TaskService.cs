using LifeOrganiser.Core.Data;
using LifeOrganiser.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace LifeOrganiser.Core.Services;

/// <summary>Everything the screens show for today.</summary>
public sealed record TodaySnapshot(
    IReadOnlyList<TaskItem> Overdue,
    IReadOnlyList<TaskItem> DueToday,
    Routine Routine,
    bool RoutineIsNow,
    IReadOnlyList<TaskItem> RoutineSteps,
    IReadOnlyList<TaskItem> ToBuy,
    int NewThoughts,
    IReadOnlyList<RecurringSection> Sections);

/// <summary>What the search page found: tasks of every kind (to-buy items included) and thoughts.</summary>
public sealed record SearchResults(IReadOnlyList<TaskItem> Tasks, IReadOnlyList<Thought> Thoughts);

/// <summary>
/// All reads and writes go through here. Each call opens a short-lived DbContext,
/// which is the usual EF Core pattern and keeps things simple for a small local database.
/// </summary>
public class TaskService
{
    private readonly Func<LifeOrganiserDb> _db;
    private readonly Func<DateTime> _now;

    public TaskService(Func<LifeOrganiserDb> dbFactory, Func<DateTime>? now = null)
    {
        _db = dbFactory;
        _now = now ?? (() => DateTime.Now);
    }

    public DateOnly Today => DateOnly.FromDateTime(_now());

    public void EnsureDatabase()
    {
        using var db = _db();
        db.Database.EnsureCreated();
        var historyIsNew = AddMissingColumns(db);
        AssignSections(db);
        if (historyIsNew) BackfillHistory(db);
    }

    /// <summary>
    /// EnsureCreated doesn't change an existing database, so columns added in later versions
    /// are added here. (If the model grows much more, switch to EF Core migrations.)
    /// </summary>
    /// <returns>True when the history table was only just added, so it should be backfilled.</returns>
    private static bool AddMissingColumns(LifeOrganiserDb db)
    {
        var conn = db.Database.GetDbConnection();
        conn.Open();
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA table_info(Tasks);";
            using var r = cmd.ExecuteReader();
            while (r.Read()) existing.Add(r.GetString(1));
        }
        if (!existing.Contains("Notes"))
            db.Database.ExecuteSqlRaw("ALTER TABLE Tasks ADD COLUMN Notes TEXT NULL;");
        if (!existing.Contains("SectionId"))
            db.Database.ExecuteSqlRaw("ALTER TABLE Tasks ADD COLUMN SectionId INTEGER NULL;");
        if (!existing.Contains("TimesPushed"))
            db.Database.ExecuteSqlRaw("ALTER TABLE Tasks ADD COLUMN TimesPushed INTEGER NOT NULL DEFAULT 0;");
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS RecurringSections (
                Id INTEGER NOT NULL CONSTRAINT PK_RecurringSections PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                IntervalCount INTEGER NOT NULL,
                IntervalUnit INTEGER NOT NULL,
                SortOrder INTEGER NOT NULL
            );
            """);

        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS TaskSteps (
                Id INTEGER NOT NULL CONSTRAINT PK_TaskSteps PRIMARY KEY AUTOINCREMENT,
                TaskId INTEGER NOT NULL,
                Title TEXT NOT NULL,
                DurationMinutes INTEGER NULL,
                DoneAt TEXT NULL,
                SortOrder INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_TaskSteps_TaskId ON TaskSteps (TaskId);
            """);

        bool hadCompletions;
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='table' AND name='Completions';";
            hadCompletions = Convert.ToInt64(cmd.ExecuteScalar()) > 0;
        }
        if (!hadCompletions)
        {
            db.Database.ExecuteSqlRaw("""
                CREATE TABLE Completions (
                    Id INTEGER NOT NULL CONSTRAINT PK_Completions PRIMARY KEY AUTOINCREMENT,
                    TaskId INTEGER NOT NULL,
                    TaskTitle TEXT NOT NULL,
                    Kind INTEGER NOT NULL,
                    SectionId INTEGER NULL,
                    SectionName TEXT NULL,
                    RepeatText TEXT NULL,
                    RepeatDays INTEGER NULL,
                    Routine INTEGER NOT NULL,
                    CompletedAt TEXT NOT NULL,
                    CompletedOn TEXT NOT NULL,
                    DueOn TEXT NULL,
                    DaysLate INTEGER NULL,
                    TaskCreatedAt TEXT NOT NULL,
                    DaysToFinish REAL NULL,
                    DaysSinceLastDone INTEGER NULL,
                    DurationMinutes INTEGER NULL,
                    TimesPushed INTEGER NOT NULL,
                    IsBackfilled INTEGER NOT NULL
                );
                CREATE INDEX IX_Completions_CompletedOn ON Completions (CompletedOn);
                CREATE INDEX IX_Completions_TaskId ON Completions (TaskId);
                """);
        }
        return !hadCompletions;
    }

    /// <summary>
    /// Runs once, when the history table is first added to an existing database: each task's last tick
    /// becomes one history row, so the Statistics pages aren't empty on day one.
    /// </summary>
    private static void BackfillHistory(LifeOrganiserDb db)
    {
        var sections = db.Sections.AsNoTracking().ToDictionary(x => x.Id);
        foreach (var t in db.Tasks.AsNoTracking().ToList())
        {
            DateTime? at = t.Kind is TaskKind.OneOff or TaskKind.ToBuy
                ? t.CompletedAt
                : t.LastDoneOn?.ToDateTime(new TimeOnly(12, 0));
            if (at is null) continue;
            var due = t.Kind == TaskKind.Recurring ? t.PreviousDue
                    : t.Kind == TaskKind.OneOff ? t.NextDue : null;
            db.Completions.Add(BuildCompletion(t, t.SectionId is int sid ? sections.GetValueOrDefault(sid) : null,
                at.Value, due, lastDone: null, backfilled: true));
        }
        db.SaveChanges();
    }

    /// <summary>Makes the history row for ticking <paramref name="t"/> at <paramref name="at"/>.</summary>
    private static Completion BuildCompletion(TaskItem t, RecurringSection? section, DateTime at, DateOnly? due,
        DateOnly? lastDone, bool backfilled)
    {
        var on = DateOnly.FromDateTime(at);
        var finishes = t.Kind is TaskKind.OneOff or TaskKind.ToBuy;
        return new Completion
        {
            TaskId = t.Id,
            TaskTitle = t.Title,
            Kind = t.Kind,
            SectionId = t.Kind == TaskKind.Recurring ? section?.Id ?? t.SectionId : null,
            SectionName = t.Kind == TaskKind.Recurring ? section?.Name : null,
            RepeatText = t.Kind == TaskKind.Recurring ? section?.EveryText : null,
            RepeatDays = t.Kind == TaskKind.Recurring
                ? (section is null ? Schedule.PeriodDays(t.Frequency) : Schedule.PeriodDays(section)) : null,
            Routine = t.Routine,
            CompletedAt = at,
            CompletedOn = on,
            DueOn = due,
            DaysLate = due is DateOnly d ? on.DayNumber - d.DayNumber : null,
            TaskCreatedAt = t.CreatedAt,
            DaysToFinish = finishes ? Math.Max(0, Math.Round((at - t.CreatedAt).TotalDays, 2)) : null,
            DaysSinceLastDone = lastDone is DateOnly l ? on.DayNumber - l.DayNumber : null,
            DurationMinutes = t.DurationMinutes,
            TimesPushed = t.TimesPushed,
            IsBackfilled = backfilled,
        };
    }

    /// <summary>
    /// Puts any recurring task without a section into the section matching its old frequency
    /// (Weekly / Monthly / Daily), creating that section if needed. Runs on every start; does
    /// nothing once everything has a section.
    /// </summary>
    private static void AssignSections(LifeOrganiserDb db)
    {
        var loose = db.Tasks.Where(t => t.Kind == TaskKind.Recurring && t.SectionId == null).ToList();
        if (loose.Count == 0) return;
        foreach (var t in loose)
            t.SectionId = FindOrCreateSection(db, t.Frequency).Id;
        db.SaveChanges();
    }

    /// <summary>A section for "weekly"/"monthly"/"daily": one with that name, else one with that repeat, else a new one.</summary>
    private static RecurringSection FindOrCreateSection(LifeOrganiserDb db, Frequency frequency)
    {
        var (name, count, unit) = Schedule.DefaultSectionFor(frequency);
        var all = db.Sections.Local.Concat(db.Sections.ToList()).Distinct().ToList();
        var match = all.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))
                    ?? all.FirstOrDefault(s => s.IntervalCount == count && s.IntervalUnit == unit);
        if (match is not null) return match;
        match = new RecurringSection
        {
            Name = name, IntervalCount = count, IntervalUnit = unit,
            SortOrder = frequency switch { Frequency.Daily => 0, Frequency.Weekly => 1, _ => 2 },
        };
        db.Sections.Add(match);
        db.SaveChanges();
        return match;
    }

    public void SetNotes(int id, string? notes)
    {
        using var db = _db();
        var t = db.Tasks.Find(id);
        if (t is null) return;
        t.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        db.SaveChanges();
    }

    // ---------- Today ----------

    public TodaySnapshot GetToday()
    {
        using var db = _db();
        var today = Today;
        var (routine, isNow) = Schedule.RoutineFor(TimeOnly.FromDateTime(_now()));

        var open = db.Tasks.AsNoTracking()
            .Where(t => t.Kind == TaskKind.Recurring || t.Kind == TaskKind.OneOff)
            .Where(t => t.CompletedAt == null && t.NextDue != null && t.NextDue <= today)
            .ToList();

        // Things ticked today stay on the list (shown done) so progress is visible and a tick can be undone.
        var startOfDay = today.ToDateTime(TimeOnly.MinValue);
        var doneToday = db.Tasks.AsNoTracking()
            .Where(t => (t.Kind == TaskKind.Recurring && t.LastDoneOn == today)
                     || (t.Kind == TaskKind.OneOff && t.CompletedAt >= startOfDay && t.NextDue != null))
            .ToList();

        var overdue = open.Where(t => t.NextDue < today).OrderBy(t => t.NextDue).ThenBy(t => t.Title).ToList();
        var dueToday = open.Where(t => t.NextDue == today)
            .Concat(doneToday.Where(t => t.PreviousDue is null || t.PreviousDue >= today || t.Kind == TaskKind.OneOff))
            .OrderBy(t => t.DurationMinutes ?? int.MaxValue).ThenBy(t => t.Title).ToList();
        // Overdue items that were ticked today show in the overdue box as done.
        overdue.AddRange(doneToday.Where(t => t.Kind == TaskKind.Recurring && t.PreviousDue < today));

        var steps = db.Tasks.AsNoTracking()
            .Where(t => t.Kind == TaskKind.RoutineStep && t.Routine == routine)
            .OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToList();

        var toBuy = db.Tasks.AsNoTracking()
            .Where(t => t.Kind == TaskKind.ToBuy && t.CompletedAt == null)
            .OrderBy(t => t.CreatedAt).ToList();

        var newThoughts = db.Thoughts.Count(t => t.Status == ThoughtStatus.New);
        var sections = db.Sections.AsNoTracking().OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToList();

        return new TodaySnapshot(overdue, dueToday, routine, isNow, steps, toBuy, newThoughts, sections);
    }

    /// <summary>Jobs that fit in the time you have: undated one-offs, plus recurring tasks due in the next week.</summary>
    public IReadOnlyList<TaskItem> GetQuickWins(int maxMinutes, int take = 5)
    {
        using var db = _db();
        var today = Today;
        var weekAhead = today.AddDays(7);
        return db.Tasks.AsNoTracking()
            .Where(t => t.CompletedAt == null && t.DurationMinutes != null && t.DurationMinutes <= maxMinutes)
            .Where(t => (t.Kind == TaskKind.OneOff && (t.NextDue == null || t.NextDue > today))
                     || (t.Kind == TaskKind.Recurring && t.NextDue > today && t.NextDue <= weekAhead))
            .OrderByDescending(t => t.DurationMinutes).ThenBy(t => t.NextDue)
            .Take(take).ToList();
    }

    // ---------- Lists ----------

    public IReadOnlyList<TaskItem> GetByKind(TaskKind kind, bool includeCompleted = false)
    {
        using var db = _db();
        var q = db.Tasks.AsNoTracking().Where(t => t.Kind == kind);
        if (!includeCompleted) q = q.Where(t => t.CompletedAt == null);
        return q.OrderBy(t => t.SortOrder).ThenBy(t => t.NextDue).ThenBy(t => t.Title).ToList();
    }

    // ---------- Ticking things off ----------

    /// <summary>Ticks a task and saves a history row for the Statistics pages.</summary>
    public void Complete(int id) => Complete(id, _now());

    private void Complete(int id, DateTime now)
    {
        using var db = _db();
        var t = db.Tasks.Find(id);
        if (t is null) return;
        var today = DateOnly.FromDateTime(now);
        RecurringSection? section = null;
        DateOnly? due;
        var lastDone = t.LastDoneOn;
        switch (t.Kind)
        {
            case TaskKind.Recurring:
                if (t.LastDoneOn == today) return;
                due = t.NextDue;
                t.PreviousDue = t.NextDue;
                t.LastDoneOn = today;
                section = t.SectionId is null ? null : db.Sections.Find(t.SectionId);
                t.NextDue = section is null ? Schedule.NextDue(t.Frequency, today) : Schedule.NextDue(section, today);
                break;
            case TaskKind.RoutineStep:
                if (t.LastDoneOn == today) return;
                due = null;
                t.LastDoneOn = today;
                break;
            default:
                if (t.CompletedAt is not null) return;
                due = t.NextDue;
                t.CompletedAt = now;
                // Ticking a task with steps ticks the steps that are left.
                foreach (var step in db.Steps.Where(x => x.TaskId == id && x.DoneAt == null)) step.DoneAt = now;
                break;
        }
        db.Completions.Add(BuildCompletion(t, section, now, due, lastDone, backfilled: false));
        t.TimesPushed = 0;
        db.SaveChanges();
    }

    /// <summary>Unticks a task and removes the history row the tick made.</summary>
    public void Uncomplete(int id)
    {
        using var db = _db();
        var t = db.Tasks.Find(id);
        if (t is null) return;
        switch (t.Kind)
        {
            case TaskKind.Recurring:
                if (t.LastDoneOn != Today) return;
                t.NextDue = t.PreviousDue;
                t.PreviousDue = null;
                t.LastDoneOn = null;
                break;
            case TaskKind.RoutineStep:
                t.LastDoneOn = null;
                break;
            default:
                if (t.CompletedAt is DateTime was)
                {
                    var steps = db.Steps.Where(x => x.TaskId == id).ToList();
                    // Unticking puts back the steps that the tick itself ticked (they share its time exactly)...
                    var tickedByTask = steps.Where(x => x.DoneAt == was).ToList();
                    foreach (var step in tickedByTask) step.DoneAt = null;
                    // ...or, if it was finished by ticking its last step, unticks that step so it doesn't look finished.
                    if (tickedByTask.Count == 0 && steps.Count > 0 && steps.All(x => x.DoneAt != null))
                        steps.OrderByDescending(x => x.DoneAt).First().DoneAt = null;
                }
                t.CompletedAt = null;
                break;
        }
        var today = Today;
        var last = db.Completions.Where(c => c.TaskId == id)
            .OrderByDescending(c => c.CompletedAt).FirstOrDefault();
        if (last is not null && (t.Kind is TaskKind.OneOff or TaskKind.ToBuy || last.CompletedOn == today))
        {
            t.TimesPushed = last.TimesPushed;
            if (t.Kind == TaskKind.Recurring && last.DaysSinceLastDone is int gap)
                t.LastDoneOn = today.AddDays(-gap);
            db.Completions.Remove(last);
        }
        db.SaveChanges();
    }

    /// <summary>"Not today": push it to tomorrow.</summary>
    public void PushToTomorrow(int id)
    {
        using var db = _db();
        var t = db.Tasks.Find(id);
        if (t is null) return;
        t.NextDue = Today.AddDays(1);
        t.TimesPushed++;
        db.SaveChanges();
    }

    // ---------- Adding, editing, deleting ----------

    /// <summary>Saves a parsed line. Returns a short confirmation, e.g. "Added to Recurring".</summary>
    public string Add(ParsedEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.Title)) return "";
        using var db = _db();
        if (entry.Kind == EntryKind.Thought)
        {
            db.Thoughts.Add(new Thought { Text = entry.Title, CreatedAt = _now() });
            db.SaveChanges();
            return "Saved to Thoughts";
        }

        var kind = entry.Kind switch
        {
            EntryKind.Recurring => TaskKind.Recurring,
            EntryKind.ToBuy => TaskKind.ToBuy,
            _ => TaskKind.OneOff,
        };
        RecurringSection? section = null;
        if (kind == TaskKind.Recurring)
        {
            section = entry.SectionName is null
                ? null
                : db.Sections.FirstOrDefault(s => s.Name.ToLower() == entry.SectionName.ToLower());
            section ??= FindOrCreateSection(db, entry.Frequency == Frequency.None ? Frequency.Weekly : entry.Frequency);
        }
        db.Tasks.Add(new TaskItem
        {
            Title = entry.Title,
            Kind = kind,
            SectionId = section?.Id,
            Frequency = kind == TaskKind.Recurring ? entry.Frequency : Frequency.None,
            DurationMinutes = entry.DurationMinutes,
            NextDue = entry.Due,
            CreatedAt = _now(),
        });
        db.SaveChanges();
        return kind switch
        {
            TaskKind.Recurring => $"Added to {section!.Name}",
            TaskKind.ToBuy => "Added to To buy",
            _ => "Added to One-offs",
        };
    }

    public void AddRoutineStep(Routine routine, string title)
    {
        if (string.IsNullOrWhiteSpace(title) || routine == Routine.None) return;
        using var db = _db();
        var next = db.Tasks.Where(t => t.Kind == TaskKind.RoutineStep && t.Routine == routine)
            .Select(t => (int?)t.SortOrder).Max() ?? 0;
        db.Tasks.Add(new TaskItem
        {
            Title = title.Trim(), Kind = TaskKind.RoutineStep, Routine = routine,
            SortOrder = next + 1, CreatedAt = _now(),
        });
        db.SaveChanges();
    }

    public IReadOnlyList<TaskItem> GetRoutineSteps(Routine routine)
    {
        using var db = _db();
        return db.Tasks.AsNoTracking()
            .Where(t => t.Kind == TaskKind.RoutineStep && t.Routine == routine)
            .OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToList();
    }

    public void Update(TaskItem changed)
    {
        using var db = _db();
        var t = db.Tasks.Find(changed.Id);
        if (t is null) return;
        t.Title = changed.Title.Trim();
        t.DurationMinutes = changed.DurationMinutes;
        t.Frequency = changed.Frequency;
        t.SectionId = changed.SectionId;
        t.NextDue = changed.NextDue;
        db.SaveChanges();
    }

    public TaskItem? GetTask(int id)
    {
        using var db = _db();
        return db.Tasks.AsNoTracking().FirstOrDefault(t => t.Id == id);
    }

    public void Delete(int id)
    {
        using var db = _db();
        var t = db.Tasks.Find(id);
        if (t is null) return;
        db.Tasks.Remove(t);
        db.Steps.RemoveRange(db.Steps.Where(x => x.TaskId == id));
        db.SaveChanges();
    }

    // ---------- Steps (subtasks of one-offs) ----------

    public IReadOnlyList<TaskStep> GetSteps(int taskId)
    {
        using var db = _db();
        return db.Steps.AsNoTracking().Where(x => x.TaskId == taskId).OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToList();
    }

    /// <summary>Steps for many tasks at once, keyed by task id. Tasks with no steps aren't in it.</summary>
    public Dictionary<int, List<TaskStep>> GetStepsFor(IEnumerable<int> taskIds)
    {
        var ids = taskIds.Distinct().ToList();
        using var db = _db();
        return db.Steps.AsNoTracking().Where(x => ids.Contains(x.TaskId)).ToList()
            .GroupBy(x => x.TaskId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToList());
    }

    /// <summary>Adds a step to the end. A time in the text ("buy hinges 10m") becomes the step's minutes.</summary>
    public void AddStep(int taskId, string text)
    {
        var (title, minutes) = ParseStep(text);
        if (title.Length == 0) return;
        using var db = _db();
        var task = db.Tasks.Find(taskId);
        if (task is null) return;
        var next = db.Steps.Where(x => x.TaskId == taskId).Select(x => (int?)x.SortOrder).Max() ?? 0;
        db.Steps.Add(new TaskStep { TaskId = taskId, Title = title, DurationMinutes = minutes, SortOrder = next + 1 });
        // A new step on a finished task means it isn't finished any more.
        if (task.CompletedAt is not null) ReopenWithoutHistory(db, task);
        db.SaveChanges();
        UpdateDurationFromSteps(taskId);
    }

    /// <summary>Ticks or unticks one step. Ticking the last one ticks the task; unticking a step of a finished task reopens it.</summary>
    public void SetStepDone(int stepId, bool done)
    {
        int taskId;
        bool allDone;
        bool taskFinished;
        var at = _now();
        using (var db = _db())
        {
            var step = db.Steps.Find(stepId);
            if (step is null || step.IsDone == done) return;
            step.DoneAt = done ? at : null;
            db.SaveChanges();
            taskId = step.TaskId;
            allDone = db.Steps.Where(x => x.TaskId == taskId).All(x => x.DoneAt != null);
            taskFinished = db.Tasks.Where(t => t.Id == taskId).Select(t => t.CompletedAt != null).FirstOrDefault();
        }
        // The task's tick is a moment later than the step's, so unticking the task later leaves this step ticked.
        if (done && allDone && !taskFinished) Complete(taskId, at.AddMilliseconds(1));
        else if (!done && taskFinished) Uncomplete(taskId);
    }

    /// <summary>
    /// Replaces a task's steps with these lines (from the Edit box), in this order. A line that matches an
    /// existing step's name keeps that step's tick.
    /// </summary>
    public void SetSteps(int taskId, IEnumerable<string> lines)
    {
        using (var db = _db())
        {
            var old = db.Steps.Where(x => x.TaskId == taskId).ToList();
            var order = 0;
            var kept = new List<TaskStep>();
            foreach (var line in lines)
            {
                var (title, minutes) = ParseStep(line);
                if (title.Length == 0) continue;
                var match = old.FirstOrDefault(x => !kept.Contains(x) && string.Equals(x.Title, title, StringComparison.CurrentCultureIgnoreCase));
                if (match is null)
                {
                    match = new TaskStep { TaskId = taskId, Title = title };
                    db.Steps.Add(match);
                }
                match.Title = title;
                match.DurationMinutes = minutes ?? (match.Id == 0 ? null : match.DurationMinutes);
                match.SortOrder = ++order;
                kept.Add(match);
            }
            db.Steps.RemoveRange(old.Where(x => !kept.Contains(x)));
            db.SaveChanges();
        }
        UpdateDurationFromSteps(taskId);
    }

    /// <summary>A step as you'd type it in the Edit box: its name, plus its time if it has one.</summary>
    public static string StepAsText(TaskStep step) =>
        step.DurationMinutes is int m ? $"{step.Title} {(m % 60 == 0 ? $"{m / 60}h" : $"{m}m")}" : step.Title;

    private (string Title, int? Minutes) ParseStep(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return ("", null);
        var e = QuickParser.Parse(text.Trim(), Today, EntryKind.OneOff);
        return (e.Title.Trim(), e.DurationMinutes);
    }

    /// <summary>If any step has a time, the task's time is the total of its steps.</summary>
    private void UpdateDurationFromSteps(int taskId)
    {
        using var db = _db();
        var minutes = db.Steps.Where(x => x.TaskId == taskId && x.DurationMinutes != null).Select(x => x.DurationMinutes!.Value).ToList();
        if (minutes.Count == 0) return;
        var task = db.Tasks.Find(taskId);
        if (task is null) return;
        task.DurationMinutes = minutes.Sum();
        db.SaveChanges();
    }

    /// <summary>Marks a finished one-off as not finished and removes the history row its tick made.</summary>
    private static void ReopenWithoutHistory(LifeOrganiserDb db, TaskItem task)
    {
        task.CompletedAt = null;
        var last = db.Completions.Where(c => c.TaskId == task.Id).OrderByDescending(c => c.CompletedAt).FirstOrDefault();
        if (last is not null) db.Completions.Remove(last);
    }

    /// <summary>Sets (or clears) the day a task is due. Used by the Planner when you drag a card.</summary>
    public void SetDue(int id, DateOnly? due)
    {
        using var db = _db();
        var t = db.Tasks.Find(id);
        if (t is null) return;
        if (due is null && t.Kind == TaskKind.Recurring) return; // recurring tasks always have a next due day
        t.NextDue = due;
        db.SaveChanges();
    }

    // ---------- Recurring sections ----------

    public IReadOnlyList<RecurringSection> GetSections()
    {
        using var db = _db();
        return db.Sections.AsNoTracking().OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToList();
    }

    /// <summary>Parses a typed line, recognising section names at the start.</summary>
    public ParsedEntry Parse(string text, EntryKind plainTextKind) =>
        QuickParser.Parse(text, Today, plainTextKind, GetSections().Select(s => s.Name));

    public RecurringSection AddSection(string name, int count, IntervalUnit unit)
    {
        using var db = _db();
        var section = new RecurringSection
        {
            Name = name.Trim(), IntervalCount = Math.Max(1, count), IntervalUnit = unit,
            SortOrder = (db.Sections.Select(s => (int?)s.SortOrder).Max() ?? 0) + 1,
        };
        db.Sections.Add(section);
        db.SaveChanges();
        return section;
    }

    /// <summary>Renames or changes a section's repeat. Tasks keep their due dates; the new repeat applies from their next tick.</summary>
    public void UpdateSection(int id, string name, int count, IntervalUnit unit)
    {
        using var db = _db();
        var s = db.Sections.Find(id);
        if (s is null) return;
        s.Name = name.Trim();
        s.IntervalCount = Math.Max(1, count);
        s.IntervalUnit = unit;
        db.SaveChanges();
    }

    /// <summary>Deletes a section. Its tasks move to <paramref name="moveTasksTo"/>, or are deleted when that is null.</summary>
    public void DeleteSection(int id, int? moveTasksTo)
    {
        using var db = _db();
        var s = db.Sections.Find(id);
        if (s is null) return;
        var tasks = db.Tasks.Where(t => t.SectionId == id).ToList();
        if (moveTasksTo is int target && target != id && db.Sections.Any(x => x.Id == target))
            foreach (var t in tasks) t.SectionId = target;
        else
            db.Tasks.RemoveRange(tasks);
        db.Sections.Remove(s);
        db.SaveChanges();
    }

    public int CountTasksInSection(int id)
    {
        using var db = _db();
        return db.Tasks.Count(t => t.SectionId == id);
    }

    // ---------- History ----------

    /// <summary>Every saved tick, oldest first. Used by <see cref="StatsCalculator"/>.</summary>
    public IReadOnlyList<Completion> GetCompletions()
    {
        using var db = _db();
        return db.Completions.AsNoTracking().OrderBy(c => c.CompletedAt).ToList();
    }

    // ---------- Planner ----------

    /// <summary>Everything for the Monday-to-Sunday week starting <paramref name="weekStart"/>.</summary>
    public PlannerWeek GetPlannerWeek(DateOnly weekStart)
    {
        List<TaskItem> tasks;
        List<Completion> ticks;
        var end = weekStart.AddDays(6);
        using (var db = _db())
        {
            tasks = db.Tasks.AsNoTracking()
                .Where(t => (t.Kind == TaskKind.Recurring || t.Kind == TaskKind.OneOff) && t.CompletedAt == null)
                .ToList();
            ticks = db.Completions.AsNoTracking()
                .Where(c => c.CompletedOn >= weekStart && c.CompletedOn <= end)
                .ToList();
        }
        var steps = GetStepsFor(tasks.Where(t => t.Kind == TaskKind.OneOff).Select(t => t.Id));
        return Planner.Build(weekStart, Today, tasks, GetSections(), ticks, steps);
    }

    // ---------- Search ----------

    /// <summary>
    /// Everything whose name (or to-buy notes, step names, or thought text) contains <paramref name="query"/>, ignoring case.
    /// Done one-offs, bought items and thoughts you're done with only come back when <paramref name="includeDone"/> is set.
    /// </summary>
    public SearchResults Search(string query, bool includeDone)
    {
        if (string.IsNullOrWhiteSpace(query)) return new SearchResults([], []);
        var pattern = SearchText.LikePattern(query);
        using var db = _db();

        var tasks = db.Tasks.AsNoTracking()
            .Where(t => EF.Functions.Like(t.Title, pattern, "\\")
                     || (t.Kind == TaskKind.ToBuy && t.Notes != null && EF.Functions.Like(t.Notes, pattern, "\\"))
                     || db.Steps.Any(x => x.TaskId == t.Id && EF.Functions.Like(x.Title, pattern, "\\")));
        if (!includeDone) tasks = tasks.Where(t => t.CompletedAt == null);

        var thoughts = db.Thoughts.AsNoTracking().Where(t => EF.Functions.Like(t.Text, pattern, "\\"));
        if (!includeDone) thoughts = thoughts.Where(t => t.Status != ThoughtStatus.Dismissed);

        // Not-done first, then by kind (recurring, routines, one-offs, to buy), then A to Z.
        var taskList = tasks.ToList()
            .OrderBy(t => t.CompletedAt is not null)
            .ThenBy(t => t.Kind switch { TaskKind.Recurring => 0, TaskKind.RoutineStep => 1, TaskKind.OneOff => 2, _ => 3 })
            .ThenBy(t => t.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var thoughtList = thoughts.ToList()
            .OrderBy(t => t.Status == ThoughtStatus.Dismissed)
            .ThenByDescending(t => t.CreatedAt)
            .ToList();
        return new SearchResults(taskList, thoughtList);
    }

    /// <summary>Ids of tasks that have at least one saved tick, so search can offer "History".</summary>
    public HashSet<int> TaskIdsWithHistory()
    {
        using var db = _db();
        return db.Completions.Select(c => c.TaskId).Distinct().ToHashSet();
    }

    // ---------- Thoughts ----------

    public IReadOnlyList<Thought> GetThoughts(ThoughtStatus status)
    {
        using var db = _db();
        return db.Thoughts.AsNoTracking().Where(t => t.Status == status)
            .OrderByDescending(t => t.CreatedAt).ToList();
    }

    public void SetThoughtStatus(int id, ThoughtStatus status)
    {
        using var db = _db();
        var t = db.Thoughts.Find(id);
        if (t is null) return;
        t.Status = status;
        db.SaveChanges();
    }

    /// <summary>Turns a thought into a task (or a to-buy item) and removes it from Thoughts.</summary>
    public string ConvertThought(int id, EntryKind kind)
    {
        using var db = _db();
        var thought = db.Thoughts.Find(id);
        if (thought is null) return "";
        var parsed = QuickParser.Parse(thought.Text, Today, kind);
        if (parsed.Kind == EntryKind.Thought) parsed = parsed with { Kind = kind };
        if (kind == EntryKind.ToBuy) parsed = parsed with { Kind = EntryKind.ToBuy, Frequency = Frequency.None };
        db.Thoughts.Remove(thought);
        db.SaveChanges();
        return Add(parsed);
    }

}
