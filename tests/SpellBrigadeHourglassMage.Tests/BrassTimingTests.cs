namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Core;
using Xunit;

public class BrassTimingTests
{
    private const float D = 6f;

    [Fact]
    public void EasingsMatchTheMockup()
    {
        Assert.Equal(0f, BrassTiming.BackOut(0f), 4);
        Assert.Equal(1f, BrassTiming.BackOut(1f), 4);
        float peak = 0f;
        for (int i = 0; i <= 100; i++) peak = System.Math.Max(peak, BrassTiming.BackOut(i / 100f));
        Assert.InRange(peak, 1.05f, 1.13f); // the mockup's curve: ~12 % overshoot
        Assert.Equal(0.875f, BrassTiming.EaseOut(0.5f), 4);
        Assert.Equal(0.125f, BrassTiming.EaseIn(0.5f), 4);
    }

    [Fact]
    public void NothingBeforeTheImpactThenAPop()
    {
        Assert.Equal(0f, BrassTiming.Scale(0.1f, D - 0.1f));
        Assert.True(BrassTiming.Scale(0.4f, D - 0.4f) > 0.3f);
        Assert.Equal(1f, BrassTiming.Scale(2f, D - 2f), 4);
        Assert.Equal(0f, BrassTiming.Scale(D, 0f), 4);       // shrunk into Horatio
        Assert.Equal(0.6f, BrassTiming.Fade(0f), 4);         // release fade ends at 60 %
    }

    [Fact]
    public void AnticipationDarkensThenSepiaTakesOver()
    {
        Assert.Equal(0f, BrassTiming.Sepia(0.2f, D - 0.2f));
        Assert.Equal(0.18f, BrassTiming.Darken(0.3f), 3);
        Assert.Equal(1f, BrassTiming.Sepia(0.4f, D - 0.4f), 4);
        Assert.Equal(0f, BrassTiming.Darken(0.4f), 4);
    }

    [Fact]
    public void TicksEverySecondUntilTheRelease()
    {
        Assert.Equal(0, BrassTiming.Ticks(1.2f, D));
        Assert.Equal(1, BrassTiming.Ticks(1.35f, D));
        Assert.Equal(4, BrassTiming.Ticks(4.9f, D));
        Assert.Equal(4, BrassTiming.Ticks(5.5f, D));          // 5.3 would be inside the release: no tick
    }

    [Fact]
    public void HandJumpsBackwardsThenRaces()
    {
        Assert.Equal(0f, BrassTiming.HandAngle(1f, D - 1f), 3);
        Assert.Equal(-30f, BrassTiming.HandAngle(1.3f + 0.25f, D - 1.55f), 2);
        Assert.Equal(-60f, BrassTiming.HandAngle(2.6f, D - 2.6f), 2);
        Assert.Equal(-120f - 720f, BrassTiming.HandAngle(D, 0f), 2);
    }

    [Fact]
    public void PulseFlashAndShock()
    {
        Assert.Equal(0.25f, BrassTiming.EdgePulse(1.3f, D), 3);
        Assert.True(BrassTiming.EdgePulse(1.6f, D) < 0.05f);
        Assert.Equal(1f, BrassTiming.Flash(0.3f), 4);
        Assert.Equal(0f, BrassTiming.Flash(0.46f), 4);
        Assert.Equal((0.15f, 1f), BrassTiming.Shock(0.3f));
        Assert.Equal(1.1f, BrassTiming.Shock(0.7f).Radius, 3);
        Assert.True(BrassTiming.FinalTick(3f));
        Assert.False(BrassTiming.FinalTick(3.5f));
    }
}
