namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Core;
using Xunit;

public class DialTimingTests
{
    [Fact]
    public void UnfoldsWithOvershootThenSettles()
    {
        Assert.Equal(0.01f * 6f, DialTiming.Radius(6f, 0f, 4f), 3);
        Assert.True(DialTiming.Radius(6f, 0.3f, 3.7f) > 6f); // overshoot
        Assert.Equal(6f, DialTiming.Radius(6f, 1f, 3f), 3);
        Assert.Equal(6f * 0.85f, DialTiming.Radius(6f, 4f, 0f), 3); // shrunk at the end
    }

    [Fact]
    public void NumeralsAppearClockwise()
    {
        float t = 0.2f; // halfway through the unfold
        Assert.Equal(1f, DialTiming.NumeralAlpha(0, t));
        Assert.True(DialTiming.NumeralAlpha(6, t) > 0f && DialTiming.NumeralAlpha(6, t) < 1f);
        Assert.Equal(0f, DialTiming.NumeralAlpha(11, t));
        Assert.Equal(1f, DialTiming.NumeralAlpha(11, 0.4f));
    }

    [Fact]
    public void HandsRunBackwardsAndRaceAtTheEnd()
    {
        float a0 = DialTiming.MinuteAngle(1f, 3f), a1 = DialTiming.MinuteAngle(1.1f, 2.9f);
        Assert.True(a1 < a0); // backwards = decreasing yaw
        float early = DialTiming.MinuteAngle(1.1f, 2.9f) - DialTiming.MinuteAngle(1f, 3f);
        float late = DialTiming.MinuteAngle(3.95f, 0.05f) - DialTiming.MinuteAngle(3.85f, 0.15f);
        Assert.True(late < early * 2.5f); // more than 2.5x faster in the race
        Assert.True(DialTiming.HourAngle(2f, 2f) > DialTiming.MinuteAngle(2f, 2f)); // hour hand slower
    }

    [Fact]
    public void FadesInFastAndOutOverTheLastSecond()
    {
        Assert.Equal(0f, DialTiming.Fade(0f, 4f));
        Assert.Equal(1f, DialTiming.Fade(1f, 3f));
        Assert.Equal(0.5f, DialTiming.Fade(3.5f, 0.5f), 3);
        Assert.Equal(0f, DialTiming.Fade(4f, 0f));
    }

    [Fact]
    public void TickPulseOnlyAfterTheUnfold()
    {
        Assert.Equal(0f, DialTiming.TickPulse(0.3f));
        Assert.Equal(1f, DialTiming.TickPulse(0.4001f), 2);
        Assert.True(DialTiming.TickPulse(1f) < 0.05f);
    }
}
