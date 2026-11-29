namespace SpellBrigadeHourglassMage.Tests;

using System;
using SpellBrigadeHourglassMage.Core;
using Xunit;

public class HeadSpringTests
{
    private static void Run(HeadSpring s, float seconds, float af, float ar, float dt = 1f / 60f)
    {
        for (float t = 0; t < seconds; t += dt) s.Step(dt, af, ar);
    }

    [Fact]
    public void LeansBackWhenStartingAndForwardWhenStopping()
    {
        var s = new HeadSpring();
        Run(s, 0.15f, 20f, 0f);          // starting to run
        Assert.True(s.TiltForward < -2f);
        s.Reset();
        Run(s, 0.15f, -20f, 0f);         // braking
        Assert.True(s.TiltForward > 2f);
    }

    [Fact]
    public void LeansOutOfATurn()
    {
        var s = new HeadSpring();
        Run(s, 0.3f, 0f, 15f);           // turning right: centripetal acceleration to the right
        Assert.True(s.TiltRight < -2f);  // the top swings out to the left
    }

    [Fact]
    public void WobblesThenSettles()
    {
        var s = new HeadSpring();
        Run(s, 0.2f, -25f, 0f);          // a hard stop
        float peak = s.TiltForward;
        bool crossed = false;
        for (int i = 0; i < 120; i++)
        {
            s.Step(1f / 60f, 0f, 0f);
            if (s.TiltForward < 0f) crossed = true; // overshoots back past upright: a wobble, not a slow sag
        }

        Assert.True(peak > 3f);
        Assert.True(crossed);
        Assert.True(Math.Abs(s.TiltForward) < 0.2f);
    }

    [Fact]
    public void NeverPassesTheLimitEvenWithHugeInputsOrHitches()
    {
        var s = new HeadSpring();
        for (int i = 0; i < 200; i++)
        {
            s.Step(i % 7 == 0 ? 0.5f : 1f / 144f, (i % 2 == 0 ? 1 : -1) * 500f, 300f);
            Assert.InRange(s.TiltForward, -s.MaxTilt, s.MaxTilt);
            Assert.InRange(s.TiltRight, -s.MaxTilt, s.MaxTilt);
        }

        s.Step(0f, 100f, 100f);           // paused: no change, no NaN
        s.Step(float.NaN, 1f, 1f);
        Assert.False(float.IsNaN(s.TiltForward));
    }
}
