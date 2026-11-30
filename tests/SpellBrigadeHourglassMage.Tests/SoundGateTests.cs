namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

/// <summary>0.9.23: sounds only from finite positions, and not a burst of pops in one frame.</summary>
public class SoundGateTests
{
    [Fact]
    public void OnlyFinitePositionsPlay()
    {
        Assert.True(SoundGate.Finite(1f, 2f, 3f));
        Assert.False(SoundGate.Finite(float.NaN, 0f, 0f));
        Assert.False(SoundGate.Finite(0f, float.PositiveInfinity, 0f));
        Assert.False(SoundGate.Finite(0f, 0f, 2e6f));
    }

    [Fact]
    public void PopsInOneFrameMakeOneSound()
    {
        float last = -10f;
        Assert.True(SoundGate.Allow(ref last, 5f, 0.05f));
        Assert.False(SoundGate.Allow(ref last, 5f, 0.05f));
        Assert.False(SoundGate.Allow(ref last, 5.03f, 0.05f));
        Assert.True(SoundGate.Allow(ref last, 5.06f, 0.05f));
        // a new run (time starts again) is never locked out
        Assert.True(SoundGate.Allow(ref last, 0.5f, 0.05f));
    }
}
