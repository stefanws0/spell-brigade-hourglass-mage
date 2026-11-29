namespace SpellBrigadeHourglassMage.Tests;

using System;
using SpellBrigadeHourglassMage.Core;
using Xunit;

public class MotionTrackerTests
{
    /// <summary>
    /// Running at a constant speed must not hold a lean: the glass comes back upright. Uneven frame times (like the
    /// game's) included.
    /// </summary>
    [Fact]
    public void ConstantSpeedReturnsTheGlassUpright()
    {
        var m = new MotionTracker();
        var s = new HeadSpring();
        float x = 0, t = 0;
        const float speed = 5f;
        var rnd = new Random(3);
        float peak = 0;
        for (int i = 0; i < 400; i++)
        {
            float dt = 1f / 60f + (float)(rnd.NextDouble() - 0.5) * 0.006f;
            t += dt;
            float v = Math.Min(speed, t * 30f);  // accelerate for ~0.17 s, then hold 5 m/s
            x += v * dt;
            m.Update(x, 0f, dt);
            s.Step(dt, m.AccelX, m.AccelZ);      // forward = +x here
            if (t < 0.5f) peak = Math.Min(peak, s.TiltForward);
        }

        Assert.True(peak < -2f);                   // it did lean back while speeding up
        Assert.True(Math.Abs(s.TiltForward) < 0.3f); // and is upright again at constant speed
        Assert.True(Math.Abs(m.AccelX) < 0.5f);
    }

    [Fact]
    public void ATeleportResetsInsteadOfFlingingTheGlass()
    {
        var m = new MotionTracker();
        m.Update(0, 0, 1f / 60f);
        m.Update(0.05f, 0, 1f / 60f);
        Assert.False(m.Update(40f, 0, 1f / 60f));
        Assert.Equal(0f, m.AccelX);
        Assert.Equal(0f, m.AccelZ);
    }
}
