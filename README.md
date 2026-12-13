# Life Organiser

A small Windows desktop app for todos and thoughts, replacing the Notion "Life tasks" database.
Built with C# / .NET 10, WPF and SQLite (EF Core).

## Running it

- **Just use it:** run `publish\LifeOrganiser.exe`. Windows SmartScreen may warn the first time
  because the exe isn't signed: click *More info* then *Run anyway*.
- **From Visual Studio / Rider:** open `LifeOrganiser.sln`, set `LifeOrganiser` as the startup project, press F5.
- **Command line:** `dotnet run --project src/LifeOrganiser`
- **Build a new exe:** `.\publish.ps1` (needs the .NET 10 SDK).

The app starts empty: everything comes from the SQLite database, so add your tasks with the
quick-add bars or Ctrl + Space.

## Using it

- **Today** shows overdue tasks, what's due today, the routine for the time of day, quick wins
  that fit the time you have, your to-buy list and new thoughts.
- **Ctrl + Space** (from any app) opens quick capture. Type one line and press Enter.
  Words are picked up automatically:
  - `weekly` / `monthly` / `daily` → recurring task, due today
  - `10m`, `1h`, `1.5h` → how long it takes
  - `today`, `tomorrow`, `monday`… → due date
  - starts with `buy` → To buy
  - `idea:` / `note:` / ends with `?` → Thoughts
  - anything else → Thoughts in quick capture (sort it later), a one-off for today on the Today bar
- Ticking a recurring task schedules the next one (a week or month from the day you ticked it).
  Untick to undo.
- Closing the window keeps the app in the tray so the shortcut always works.
  Right-click the tray icon → **Exit** to quit.
- **Recurring sections:** Weekly and Monthly are sections, and you can add your own with
  **+ New section** (e.g. "Self Care", every 3 days). Each section has Edit/Delete and its own add box.
  Ticking a task schedules it again using its section's repeat. Changing a section's repeat keeps
  tasks' current due dates; the new repeat applies from their next tick.
- On **Today**, recurring tasks show their section first, e.g. "Weekly - Clear out fridge".
- Starting a quick-add line with a section name puts the task there: "self care moisturise 5m".
- **To buy:** each item has a notes box for links, sizes or prices; a link gets an *Open link* button.
- **Statistics** (sidebar, under Lists): every tick is saved with details (when, the due day, days late,
  how long a one-off took from adding to ticking, times pushed with "Not today", duration...). Unticking removes it.
  - **Summary:** big numbers for the last 30 days / 3 months / all time, a weekly chart, on time by section,
    and the tasks that slip most often.
  - **Task history:** pick a section (or One-offs, To buy, a routine) or one task to see its numbers,
    a timeline of when it was done, and the recent ticks.
  - History keeps the task and section names, so it survives renames and deletes. The first time this version
    runs, each task's last tick is copied in so the pages aren't empty.
- **Steps for big one-offs:** on the One-offs page, click *+ Add steps* (or the progress text) under a task to open its
  steps, tick them, and add more ("buy hinges 10m"). Ticking the last step ticks the task; ticking the task ticks the steps
  that are left (untick it to put them back). Rename, reorder or remove steps in the Edit box (one per line). If steps have
  times, the task's time is their total. Today shows a task's progress and its next step.
- **Planner** (sidebar, under Today): the week from Monday to Sunday. Recurring tasks sit on their next due day, with later
  repeats faded (↻), coloured by section. One-offs sit on their due day; ones with no day are in *Not planned yet*.
  Drag a card to another day to change its due day (today or later), or drag a one-off back to *Not planned yet*.
  Days that have passed show what you ticked. Double-click a card to edit it. Overdue tasks stay on Today.
- **Search everything** (top of the sidebar, or **Ctrl + F**): type and results show straight away, grouped into
  Tasks, To buy and Thoughts, with the match highlighted. It looks in task names, to-buy notes and thoughts, ignoring case.
  Each result can be ticked, edited, opened in its list (*Go to* highlights it) or, if it has ticks, opened in Task history.
  Finished one-offs, bought items and thoughts you're done with only show if you tick *Include done and bought*.
  **Esc** clears the search and goes back to the page you were on.
- **Settings:** light mode (default) or dark mode (the app starts in dark), change the shortcut,
  start with Windows, back up.

## Where data lives

`%LocalAppData%\LifeOrganiser\`
- `lifeorganiser.db`: the SQLite database (open it with DB Browser for SQLite if you're curious; tick history is in the `Completions` table)
- `settings.json`: theme, shortcut, startup
- `Backups\`: copies made with **Settings → Back up now**

## Code layout

```
src/LifeOrganiser.Core/        No UI. Models, EF Core DbContext, and the logic:
  Models/                  TaskItem (recurring, one-off, to-buy, routine step), TaskStep (steps of a one-off), Thought, Completion (tick history)
  Data/LifeOrganiserDb.cs      DbContext (SQLite)
  Services/QuickParser.cs  Turns "clean oven monthly 10m" into a task
  Services/TaskService.cs  All reads/writes: Today view, ticking, adding, thoughts
  Services/Schedule.cs     Next-due dates, routine times, display text
  Services/Planner.cs      Works out which tasks fall on which day of a week (pure, tested)
  Services/SearchText.cs   Search helpers: match highlighting and the LIKE pattern
  Services/StatsCalculator.cs  Turns the tick history into the Statistics numbers (pure, tested)
src/LifeOrganiser/             The WPF app (MVVM with CommunityToolkit.Mvvm)
  App.xaml.cs              Startup wiring: tray, hotkey, windows
  Themes/                  Dark.xaml / Light.xaml colours, Styles.xaml control styles
  Services/                Global hotkey, tray icon, settings, theme switching, startup registry
  ViewModels/  Views/      One pair per screen
tests/LifeOrganiser.Core.Tests xUnit tests for the parser and task logic: `dotnet test`
```

The database is created with `EnsureCreated()`. If you later change the model, either delete
`lifeorganiser.db` (losing data) or switch to EF Core migrations (`dotnet ef migrations add Initial`).
