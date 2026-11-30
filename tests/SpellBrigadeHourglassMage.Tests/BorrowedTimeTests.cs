namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class BorrowedTimeTests
{
    [Fact]
    public void FireRateIsOneOverTheCooldown()
    {
        Assert.Equal(0.4f, BorrowedTimeMath.FireRateFor(2.5f), 5);
        Assert.Equal(100f, BorrowedTimeMath.FireRateFor(0f));
    }

    [Fact]
    public void StatsScaleTheDuration()
    {
        Assert.Equal(4.5f, BorrowedTimeMath.ScaleByStat(3f, 1.5f, 1f), 4);   // +50 % Lifetime
        Assert.Equal(3f, BorrowedTimeMath.ScaleByStat(3f, 1f, 0f));          // unknown base: unscaled
    }

    [Fact]
    public void ProgressRunsFromStartToEnd()
    {
        Assert.Equal(0f, BorrowedTimeMath.Progress(10f, 10f, 3f));
        Assert.Equal(0.5f, BorrowedTimeMath.Progress(11.5f, 10f, 3f), 4);
        Assert.Equal(1f, BorrowedTimeMath.Progress(20f, 10f, 3f));
    }

    [Fact]
    public void DescriptionUsesTheSettings()
    {
        var d = SpellTexts.Description(new BorrowedTimeSettings());
        Assert.Contains("3 s", d);
        Assert.Contains("10", d);
    }
}
