using System.Globalization;
using System.Text.RegularExpressions;
using LifeOrganiser.Core.Models;

namespace LifeOrganiser.Core.Services;

/// <summary>What a typed line turns into.</summary>
public enum EntryKind
{
    Thought,
    OneOff,
    Recurring,
    ToBuy,
}

public sealed record ParsedEntry(
    string Title,
    EntryKind Kind,
    Frequency Frequency,
    int? DurationMinutes,
    DateOnly? Due)
{
    /// <summary>A recurring section named at the start of the text, e.g. "Self Care" in "self care moisturise 5m".</summary>
    public string? SectionName { get; init; }

    /// <summary>Short summary shown under the input, e.g. "Recurring · Monthly · 10 min · Due today".</summary>
    public string Describe(DateOnly today)
    {
        var parts = new List<string>
        {
            Kind switch
            {
                EntryKind.Thought => "Thought",
                EntryKind.OneOff => "One-off",
                EntryKind.Recurring => "Recurring",
                EntryKind.ToBuy => "To buy",
                _ => Kind.ToString(),
            },
        };
        if (SectionName is not null) parts.Add(SectionName);
        else if (Frequency != Frequency.None) parts.Add(Frequency.ToString());
        if (DurationMinutes is not null) parts.Add(Schedule.DurationText(DurationMinutes));
        if (Due is not null) parts.Add(Schedule.DueText(Due, today));
        return string.Join(" · ", parts);
    }
}

/// <summary>
/// Turns one typed line into an entry, so adding things needs no forms.
/// Examples:
///   "clean oven monthly 10m"   -> Recurring, Monthly, 10 min, due today
///   "buy batteries"            -> To buy
///   "fix gate 30m tomorrow"    -> One-off, 30 min, due tomorrow
///   "idea: paint the hallway"  -> Thought
/// </summary>
public static partial class QuickParser
{
    [GeneratedRegex(@"^\s*(idea|thought|note|remember)\s*[:\-]?\s*", RegexOptions.IgnoreCase)]
    private static partial Regex ThoughtPrefix();

    [GeneratedRegex(@"^\s*(task|todo)\s*[:\-]\s*", RegexOptions.IgnoreCase)]
    private static partial Regex TaskPrefix();

    [GeneratedRegex(@"^\s*buy\b", RegexOptions.IgnoreCase)]
    private static partial Regex BuyPrefix();

    [GeneratedRegex(@"\b(daily|every\s*day|weekly|every\s*week|monthly|every\s*month)\b", RegexOptions.IgnoreCase)]
    private static partial Regex FrequencyWord();

    [GeneratedRegex(@"\b(\d+(?:\.\d+)?)\s*(m|mins?|minutes?|h|hrs?|hours?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DurationWord();

    [GeneratedRegex(@"\b(today|tomorrow|monday|tuesday|wednesday|thursday|friday|saturday|sunday)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DueWord();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();

    /// <param name="input">What was typed.</param>
    /// <param name="today">Today's date, used for "tomorrow", weekdays and recurring tasks.</param>
    /// <param name="plainTextKind">What a line with no hints becomes (Thought in quick capture, One-off on the Today bar).</param>
    /// <param name="sectionNames">Recurring section names. Starting the text with one ("self care moisturise")
    /// puts the task in that section. Only the start is checked, so a name like "Home" doesn't catch "tidy home".</param>
    public static ParsedEntry Parse(string input, DateOnly today, EntryKind plainTextKind = EntryKind.Thought,
        IEnumerable<string>? sectionNames = null)
    {
        var text = (input ?? "").Trim();
        if (text.Length == 0) return new ParsedEntry("", plainTextKind, Frequency.None, null, null);

        // Explicit thought: "idea: ...", or a question.
        var thought = ThoughtPrefix().Match(text);
        if (thought.Success || text.EndsWith('?'))
        {
            var t = thought.Success ? text[thought.Length..] : text;
            return new ParsedEntry(Tidy(t), EntryKind.Thought, Frequency.None, null, null);
        }

        var forcedTask = TaskPrefix().Match(text);
        if (forcedTask.Success) text = text[forcedTask.Length..];

        string? sectionName = null;
        foreach (var name in (sectionNames ?? []).Where(n => n.Length > 0).OrderByDescending(n => n.Length))
        {
            if (!text.StartsWith(name, StringComparison.OrdinalIgnoreCase)) continue;
            var rest = text[name.Length..];
            if (rest.Length > 0 && !(char.IsWhiteSpace(rest[0]) || rest[0] is ':' or '-')) continue;
            sectionName = name;
            text = rest.TrimStart(' ', ':', '-');
            break;
        }

        var isBuy = sectionName is null && BuyPrefix().IsMatch(text);

        var frequency = Frequency.None;
        var f = FrequencyWord().Match(text);
        if (f.Success)
        {
            var w = f.Value.ToLowerInvariant();
            frequency = w.Contains("day") || w == "daily" ? Frequency.Daily
                : w.Contains("week") ? Frequency.Weekly
                : Frequency.Monthly;
            text = text.Remove(f.Index, f.Length);
        }

        int? duration = null;
        var d = DurationWord().Match(text);
        if (d.Success)
        {
            var amount = double.Parse(d.Groups[1].Value, CultureInfo.InvariantCulture);
            var isHours = d.Groups[2].Value.StartsWith('h') || d.Groups[2].Value.StartsWith('H');
            duration = (int)Math.Round(isHours ? amount * 60 : amount);
            text = text.Remove(d.Index, d.Length);
        }

        DateOnly? due = null;
        var dw = DueWord().Match(text);
        if (dw.Success)
        {
            due = ResolveDay(dw.Value, today);
            text = text.Remove(dw.Index, dw.Length);
        }

        EntryKind kind;
        if (isBuy) kind = EntryKind.ToBuy;
        else if (frequency != Frequency.None || sectionName is not null) kind = EntryKind.Recurring;
        else if (forcedTask.Success || duration is not null || due is not null) kind = EntryKind.OneOff;
        else kind = plainTextKind;

        if (kind == EntryKind.Recurring) due ??= today;
        if (kind == EntryKind.ToBuy) frequency = Frequency.None;

        return new ParsedEntry(Tidy(text), kind, frequency, duration, due) { SectionName = sectionName };
    }

    private static DateOnly ResolveDay(string word, DateOnly today)
    {
        word = word.ToLowerInvariant();
        if (word == "today") return today;
        if (word == "tomorrow") return today.AddDays(1);
        var target = Enum.Parse<DayOfWeek>(word, ignoreCase: true);
        var ahead = ((int)target - (int)today.DayOfWeek + 7) % 7;
        return today.AddDays(ahead);
    }

    private static string Tidy(string s)
    {
        s = Spaces().Replace(s, " ").Trim().Trim(',', '-', ':', ';').Trim();
        if (s.Length == 0) return s;
        return char.ToUpper(s[0], CultureInfo.CurrentCulture) + s[1..];
    }
}
