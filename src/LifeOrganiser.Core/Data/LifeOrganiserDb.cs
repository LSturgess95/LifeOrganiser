using LifeOrganiser.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace LifeOrganiser.Core.Data;

public class LifeOrganiserDb : DbContext
{
    private readonly string _dbPath;

    public LifeOrganiserDb(string dbPath) => _dbPath = dbPath;

    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<Thought> Thoughts => Set<Thought>();
    public DbSet<RecurringSection> Sections => Set<RecurringSection>();
    public DbSet<Completion> Completions => Set<Completion>();
    public DbSet<TaskStep> Steps => Set<TaskStep>();

    protected override void OnConfiguring(DbContextOptionsBuilder options)
        => options.UseSqlite($"Data Source={_dbPath}");

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<TaskItem>(e =>
        {
            e.Property(t => t.Title).IsRequired();
            e.HasIndex(t => new { t.Kind, t.NextDue });
            e.Ignore(t => t.IsCompleted);
        });
        b.Entity<Thought>().Property(t => t.Text).IsRequired();
        b.Entity<RecurringSection>(e =>
        {
            e.ToTable("RecurringSections");
            e.Property(s => s.Name).IsRequired();
            e.Ignore(s => s.EveryText);
        });
        b.Entity<TaskStep>(e =>
        {
            e.ToTable("TaskSteps");
            e.Property(x => x.Title).IsRequired();
            e.HasIndex(x => x.TaskId);
            e.Ignore(x => x.IsDone);
        });
        b.Entity<Completion>(e =>
        {
            e.Property(c => c.TaskTitle).IsRequired();
            e.HasIndex(c => c.CompletedOn);
            e.HasIndex(c => c.TaskId);
            e.Ignore(c => c.IsLate);
        });
    }
}
