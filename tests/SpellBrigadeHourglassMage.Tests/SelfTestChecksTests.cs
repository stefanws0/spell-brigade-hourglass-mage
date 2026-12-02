using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class SelfTestChecksTests
{
    [Fact]
    public void SlowerInsideThanOutsidePasses()
    {
        var s = new SpeedSamples();
        s.Add(true, 0.3f, 1f);
        s.Add(true, 0.35f, 1f);
        s.Add(false, 1f, 1f);
        Assert.Equal("PASS", s.Verdict);
        Assert.False(s.OutsideIsReference);
        Assert.Equal(0.325f, s.InsideAverage, 3);
    }

    [Fact]
    public void NoProjectileInsideIsASkipAndNoSlowIsAFail()
    {
        var s = new SpeedSamples();
        s.Add(false, 1f, 1f);
        Assert.Equal("SKIP", s.Verdict);
        s.Add(true, 1f, 1f);
        Assert.Equal("FAIL", s.Verdict);
    }

    [Fact]
    public void WithNothingOutsideTheUnslowedFactorIsTheReference()
    {
        var s = new SpeedSamples();
        s.Add(true, 0.5f, 1.2f);
        s.Add(true, float.NaN, 1f); // dropped
        Assert.True(s.OutsideIsReference);
        Assert.Equal(1.2f, s.OutsideAverage, 3);
        Assert.Equal("PASS", s.Verdict);
    }

    [Fact]
    public void BannerOnThenOffAfterThreeSecondsPasses()
    {
        var b = new BannerCheck();
        b.Start(10f);
        b.Observe(10.02f, true, 10f);
        b.Observe(11f, true, 10f);
        Assert.Equal("RUNNING", b.Verdict);
        b.Observe(13.02f, false, 10f);
        Assert.True(b.Done);
        Assert.Equal("PASS", b.Verdict);
    }

    [Fact]
    public void ALaterMessageMovesTheOffTime()
    {
        var b = new BannerCheck();
        b.Start(10f);
        b.Observe(10.02f, true, 10f);
        b.Observe(12f, true, 11.5f);    // another grant's message
        b.Observe(13.02f, true, 11.5f); // still on: fine
        b.Observe(14.52f, false, 11.5f);
        Assert.Equal("PASS", b.Verdict);
    }

    [Fact]
    public void ABannerThatNeverShowsOrNeverGoesOffFails()
    {
        var never = new BannerCheck();
        never.Start(0f);
        for (float t = 0f; t <= 21f; t += 0.5f) never.Observe(t, false, 0f);
        Assert.Equal("FAIL", never.Verdict);

        var stuck = new BannerCheck();
        stuck.Start(0f);
        for (float t = 0f; t <= 21f; t += 0.5f) stuck.Observe(t, true, 0f);
        Assert.Equal("FAIL", stuck.Verdict);
    }
}
