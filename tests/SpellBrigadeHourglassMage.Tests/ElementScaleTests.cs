namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class ElementScaleTests
{
    [Fact]
    public void ParsesFactorsAndDefaultsToOne()
    {
        var m = ElementScale.Parse("5=0.3; 16=0.45,bad,7=x,9=9");
        Assert.Equal(0.3f, ElementScale.For(m, 5), 4);
        Assert.Equal(0.45f, ElementScale.For(m, 16), 4);
        Assert.Equal(1f, ElementScale.For(m, 3), 4);
        Assert.Equal(1f, ElementScale.For(m, 9), 4); // out of range ignored
        Assert.Empty(ElementScale.Parse(""));
    }
}
