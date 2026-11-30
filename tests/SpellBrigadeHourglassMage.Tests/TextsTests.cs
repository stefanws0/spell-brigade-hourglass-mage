namespace SpellBrigadeHourglassMage.Tests;

using System.Linq;
using SpellBrigadeHourglassMage.Core;
using Xunit;

public class TextsTests
{
    [Fact]
    public void TraitShowsTheConfiguredNumbers()
    {
        var t = Texts.Trait(new LastGrainSettings());
        Assert.Contains("Last Grain", t);
        Assert.Contains("30%", t);
        Assert.Contains("70% slower", t);
        Assert.Contains("7.8 m", t);
        Assert.Contains("6 s", t);
        Assert.Contains("45 s", t);
    }

    [Fact]
    public void NameIsUsedEverywhere()
    {
        var e = Texts.Entries(new LastGrainSettings());
        Assert.Equal(Texts.Name, e.Single(x => x.Key == "Character_1000").Text);
        Assert.Contains(Texts.Name, Texts.Description(new LastGrainSettings()));
        Assert.Equal("Horatio", Texts.Name);
        Assert.DoesNotContain("the Horatio", Texts.Description(new LastGrainSettings()));
        Assert.Equal(e.Count, e.Select(x => x.Key).Distinct().Count());
    }

    // The outfit panel shows the tagline under the name; past about 40 characters (the Candle's) it wraps onto a
    // second line and runs into the READY button.
    [Fact]
    public void EverySkinTaglineFitsOnOneLine()
    {
        foreach (var s in Skins.All)
            Assert.True(s.Description.Length <= 40, $"{s.Key}: \"{s.Description}\" is {s.Description.Length} chars");
    }
}
