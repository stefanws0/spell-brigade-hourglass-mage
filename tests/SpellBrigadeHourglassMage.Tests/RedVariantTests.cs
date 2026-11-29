namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class RedVariantTests
{
    [Fact]
    public void ChainStacksToFive()
    {
        Assert.Equal(5, RedVariantMath.MaxStacks(RedVariantMath.ChainReaction));
        Assert.Equal(1, RedVariantMath.MaxStacks(RedVariantMath.Inheritance));
        Assert.Equal(5, RedVariantMath.ChainTargets(9));
        Assert.Equal(0, RedVariantMath.ChainTargets(0));
    }

    [Fact]
    public void RippleDueIsZeroToSixtyMs()
    {
        Assert.Equal(10f, RedVariantMath.RippleDue(10f, 0f, 7f), 4);
        Assert.Equal(10.06f, RedVariantMath.RippleDue(10f, 7f, 7f), 4);
        Assert.Equal(10.03f, RedVariantMath.RippleDue(10f, 3.5f, 7f), 4);
    }

    [Fact]
    public void InheritanceMovesTheClockWithItsTimeAndBank()
    {
        var book = new ClockBook<int>();
        var c = book.TryPin(1, 7, 0f, 3f, 100f, 2f, 0)!;
        book.Bank(1, 40f, 0.5f);
        Assert.True(book.Move(c, 2, 50f));
        Assert.False(book.HasEnemy(1));
        Assert.True(book.Has(2, 7));
        Assert.Equal(20f, c.Bank, 3);
        Assert.Equal(3f, c.DueAt, 3);
        book.TryPin(3, 7, 0f, 3f, 100f, 2f, 0);
        Assert.False(book.Move(c, 3, 50f)); // that enemy already has this owner's clock
    }

    [Fact]
    public void ChainedClocksBankAtTheirShareAndFrozenClocksWait()
    {
        var book = new ClockBook<int>();
        var c = book.TryPin(1, 7, 0f, 1f, 100f, 10f, 0)!;
        c.ShareScale = 0.5f;
        book.Bank(1, 40f, 0.5f);
        Assert.Equal(10f, c.Bank, 3);
        c.Frozen = true;
        Assert.Empty(book.TakeDue(5f));
        c.Frozen = false;
        Assert.Single(book.TakeDue(5f));
    }
}
