using LifeOrganiser.Core.Models;
using LifeOrganiser.Core.Services;

namespace LifeOrganiser.Core.Tests;

public class QuickParserTests
{
    // A Saturday.
    private static readonly DateOnly Today = new(2026, 12, 12);

    [Fact]
    public void Recurring_with_duration_is_due_today()
    {
        var e = QuickParser.Parse("clean oven monthly 10m", Today);
        Assert.Equal("Clean oven", e.Title);
        Assert.Equal(EntryKind.Recurring, e.Kind);
        Assert.Equal(Frequency.Monthly, e.Frequency);
        Assert.Equal(10, e.DurationMinutes);
        Assert.Equal(Today, e.Due);
    }

    [Fact]
    public void Buy_goes_to_shopping_list()
    {
        var e = QuickParser.Parse("buy batteries", Today);
        Assert.Equal(EntryKind.ToBuy, e.Kind);
        Assert.Equal("Buy batteries", e.Title);
    }

    [Fact]
    public void Duration_and_day_make_a_one_off()
    {
        var e = QuickParser.Parse("fix gate 1.5h tomorrow", Today);
        Assert.Equal(EntryKind.OneOff, e.Kind);
        Assert.Equal("Fix gate", e.Title);
        Assert.Equal(90, e.DurationMinutes);
        Assert.Equal(Today.AddDays(1), e.Due);
    }

    [Fact]
    public void Weekday_resolves_to_next_occurrence()
    {
        var e = QuickParser.Parse("call plumber monday", Today);
        Assert.Equal(new DateOnly(2026, 12, 14), e.Due);
    }

    [Fact]
    public void Plain_text_uses_the_default_kind()
    {
        Assert.Equal(EntryKind.Thought, QuickParser.Parse("paint the hallway", Today).Kind);
        Assert.Equal(EntryKind.OneOff, QuickParser.Parse("paint the hallway", Today, EntryKind.OneOff).Kind);
    }

    [Theory]
    [InlineData("idea: paint the hallway green", "Paint the hallway green")]
    [InlineData("did I lock the shed?", "Did I lock the shed?")]
    public void Ideas_and_questions_are_thoughts(string input, string title)
    {
        var e = QuickParser.Parse(input, Today, EntryKind.OneOff);
        Assert.Equal(EntryKind.Thought, e.Kind);
        Assert.Equal(title, e.Title);
    }

    [Fact]
    public void Describe_is_readable()
    {
        var e = QuickParser.Parse("clean oven monthly 10m", Today);
        Assert.Equal("Recurring · Monthly · 10 min · Due today", e.Describe(Today));
    }
}
