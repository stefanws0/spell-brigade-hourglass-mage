namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class WoundTests
{
    [Fact]
    public void DefaultsMatchTheSpec()
    {
        var s = new BorrowedTimeSettings();
        Assert.Equal(4f, s.Cooldown);
        Assert.Equal(3f, s.WoundDuration);
        Assert.Equal(0.4f, s.WoundRecord);
        Assert.Equal(5f, s.WoundMaxDuration);
        Assert.Equal(0.5f, s.GrowAtFractionOfMaxHp);
        Assert.Equal(3f, s.TransferRadius);
        Assert.Equal(0.25f, BorrowedTimeMath.FireRateFor(4f), 5);
    }

    [Fact]
    public void RecordsItsShareOfEveryHitAndIgnoresJunk()
    {
        float r = WoundMath.Record(0f, 50f, 0.4f);
        r = WoundMath.Record(r, 25f, 0.4f);
        Assert.Equal(30f, r, 4);
        Assert.Equal(30f, WoundMath.Record(r, -5f, 0.4f));
        Assert.Equal(30f, WoundMath.Record(r, float.NaN, 0.4f));
    }

    [Fact]
    public void GrowsSpinsAndGlowsWithTheFill()
    {
        Assert.Equal(0.5f, WoundMath.Fill(25f, 100f, 0.5f), 4);
        Assert.Equal(1f, WoundMath.Fill(500f, 100f, 0.5f));
        Assert.Equal(-120f, WoundMath.Spin(0f));
        Assert.Equal(-600f, WoundMath.Spin(1f));
        Assert.Equal(1f, WoundMath.Scale(0f));
        Assert.Equal(1.6f, WoundMath.Scale(1f), 4);
        Assert.True(WoundMath.Scale(0.5f) > 1.3f); // ease-out: past halfway at half
        Assert.Equal(1.8f, WoundMath.Emission(1f), 4);
        Assert.Equal(1.06f, WoundMath.Pulse(0.03f));
        Assert.Equal(1f, WoundMath.Pulse(0.1f));
    }

    [Fact]
    public void OneWoundPerEnemyExtendsByASecondUpToTheMax()
    {
        var book = new WoundBook<int>();
        var (w, isNew) = book.Stick(1, 7, 0f, 3f, 5f, 100f, () => 0);
        Assert.True(isNew);
        var (w2, again) = book.Stick(1, 8, 0.5f, 3f, 5f, 100f, () => 0);
        Assert.False(again);
        Assert.Same(w, w2);
        Assert.Equal(4f, w.Duration);
        book.Stick(1, 7, 1f, 3f, 5f, 100f, () => 0);
        book.Stick(1, 7, 1f, 3f, 5f, 100f, () => 0);
        Assert.Equal(5f, w.Duration);
        Assert.Equal(7UL, w.Owner); // the first thrower keeps it
    }

    [Fact]
    public void FrozenWoundsWaitAndThePopArcRises()
    {
        var book = new WoundBook<int>();
        var (w, _) = book.Stick(1, 7, 0f, 1f, 5f, 100f, () => 0);
        Assert.True(book.Record(1, 40f, 0.4f));
        Assert.Equal(16f, w.Recorded, 4);
        w.Frozen = true;
        Assert.Empty(book.TakeDue(9f));
        w.Frozen = false;
        Assert.Single(book.TakeDue(9f));
        Assert.Equal(1.2f, WoundMath.Pop(WoundMath.PopTime).Up, 3);
        Assert.Equal(0f, WoundMath.Pop(WoundMath.PopTime).Alpha, 3);
        Assert.Equal((0.3f, 1f), WoundMath.Ring(0f));
        Assert.Equal(1.4f, WoundMath.Ring(WoundMath.RingTime).Radius, 3);
        Assert.Equal(0.06f, WoundMath.Stagger(7f, 7f), 4);
    }

    [Fact]
    public void RedUpgradesHaveCardsAndOneStackEach()
    {
        Assert.Equal(new[] { 204, 205, 206, 207 }, WoundVariants.Ours);
        foreach (var v in WoundVariants.Ours)
        {
            Assert.NotEqual("?", WoundVariants.Name(v));
            Assert.NotEmpty(WoundVariants.Description(v));
            Assert.Equal(1, WoundVariants.MaxStacks(v)); // 0.9.23: Explosion is one pick
        }
    }

    [Fact]
    public void ChainBouncesRecordLessEachTime()
    {
        Assert.Equal(1f, WoundVariants.ChainScale(0, 0.75f));
        Assert.Equal(0.5625f, WoundVariants.ChainScale(2, 0.75f), 4);
        var book = new WoundBook<int>();
        var (w, _) = book.Stick(1, 7, 0f, 3f, 5f, 100f, () => 0);
        w.Scale = 0.75f;
        book.Record(1, 100f, 0.4f);
        Assert.Equal(30f, w.Recorded, 3);
    }

    [Fact]
    public void HitTicksCountHitsUpToTheMaxAndPayTicksTimesTheCog()
    {
        Assert.Equal(WoundMode.HitTicks, new BorrowedTimeSettings().Mode);
        var book = new WoundBook<int>();
        var (w, _) = book.Stick(1, 7, 0f, 3f, 5f, 100f, () => 0);
        w.TickDamage = 20f;
        for (int i = 0; i < 14; i++) book.Record(1, 5f, WoundMode.HitTicks, 0.4f, 10);
        Assert.Equal(10, w.Ticks);
        Assert.Equal(200f, WoundMath.Payout(w, WoundMode.HitTicks));
        Assert.Equal(1f, WoundMath.Fill(w, WoundMode.HitTicks, 10, 0.5f));
        w.Scale = 0.75f;
        Assert.Equal(150f, WoundMath.Payout(w, WoundMode.HitTicks));
        Assert.False(book.Record(1, -3f, WoundMode.HitTicks, 0.4f, 10)); // healing isn't a hit
    }

    [Fact]
    public void SizeFollowsTheTicksAndThePopStageShows()
    {
        Assert.Equal(0.5f, WoundMath.Size(0f, 0.5f, 1f));
        Assert.Equal(1f, WoundMath.Size(1f, 0.5f, 1f));
        Assert.Equal(0f, WoundMath.Halo(0.6f, 0f));
        Assert.True(WoundMath.Halo(0.7f, 1f / 16f) > 0.85f);   // 4 Hz pulse peak
        Assert.Equal(-600f, WoundMath.SpinFor(0.7f));
        Assert.Equal(-120f, WoundMath.SpinFor(0f));
    }

    [Fact]
    public void DotModesSplitTheDamage()
    {
        Assert.Equal(WoundDotMode.TicksPlusPop, new BorrowedTimeSettings().DotMode);
        Assert.Equal(20f, WoundMath.DotDamage(WoundDotMode.TicksPlusPop, 100f, 0.2f, 5));
        Assert.Equal(40f, WoundMath.DotDamage(WoundDotMode.GrowingTicks, 100f, 0.2f, 5), 3);
        Assert.Equal(0f, WoundMath.DotDamage(WoundDotMode.PopOnly, 100f, 0.2f, 5));
        Assert.Equal(1f, WoundMath.PopShare(WoundDotMode.TicksPlusPop));
        Assert.Equal(0.5f, WoundMath.PopShare(WoundDotMode.GrowingTicks));
        Assert.Equal(0f, WoundMath.PopShare(WoundDotMode.TicksOnly));
    }

    [Fact]
    public void CogRimFollowsTheOutlineAndGrowsWithFill()
    {
        // a square of side 2: the outline's largest radius is at the corners (sqrt 2), the smallest at the sides (1)
        var xy = new System.Collections.Generic.List<float>();
        for (int i = 0; i <= 100; i++)
        {
            float t = -1f + 2f * i / 100f;
            xy.AddRange(new[] { t, 1f, t, -1f, 1f, t, -1f, t });
        }

        var r = CogRim.Outline(xy.ToArray(), 64);
        Assert.InRange(r[8], 1.35f, 1.42f);     // 45 degrees: a corner
        Assert.InRange(r[0], 0.99f, 1.05f);     // 0 degrees: a side
        Assert.True(CogRim.Strength(1f, 0f) > CogRim.Strength(0f, 0f)); // 0.9.17: nearly full from fresh (0.85), full at 1
        Assert.InRange(CogRim.Strength(0f, 0f), 0.84f, 0.86f);
        Assert.InRange(CogRim.Strength(0.5f, 1f) / CogRim.Strength(0.5f, 0f), 0.19f, 0.21f); // the flicker dims it to 20 %
        Assert.InRange(CogRim.Dim(0.5f), 0.59f, 0.61f);
        // 0.9.17: the edge only on the tooth tips: 8 teeth of 6 bins at radius 1 over a root of 0.8 (gaps 9 bins)
        var teeth = new float[120];
        for (int b = 0; b < teeth.Length; b++) teeth[b] = b % 15 < 6 ? 1f : 0.8f;
        var tips = CogRim.Tips(teeth, grow: 0);
        for (int b = 0; b < teeth.Length; b++) Assert.Equal(b % 15 < 6, tips[b]);
        var grown = CogRim.Tips(teeth); // one bin round each tooth's corner, the gap's middle stays dark
        Assert.True(grown[14] && grown[6] && !grown[7] && !grown[10] && !grown[13]);
        Assert.All(CogRim.Tips(new[] { 1f, 0.98f, 1f, 0.99f }), t => Assert.True(t)); // no teeth: a full ring
        // 0.9.16: Perlin's usual 0.3..0.7 already swings most of the way
        Assert.InRange(CogRim.Flicker(0.7f, 0.4f), 1.19f, 1.21f);
        Assert.InRange(CogRim.Flicker(0.3f, 0.4f), 0.79f, 0.81f);
        Assert.InRange(CogRim.Flicker(0.95f, 0.4f), 1.399f, 1.401f);
    }

    [Fact]
    public void WarmRimsGetHotterCoolOnesStay()
    {
        var (fire, warm) = CogRim.Tint(new Rgb(1f, 0.25f, 0.03f));
        Assert.True(warm);
        Assert.True(fire.G > 0.45f && fire.B > 0.25f && fire.R <= 1f); // 0.9.17 round 6: a third of the way to near-white, still orange
        var (blue, cool) = CogRim.Tint(new Rgb(0f, 0.63f, 1f));
        Assert.False(cool);
        Assert.Equal(new Rgb(0f, 0.63f, 1f), blue);
        Assert.False(CogRim.Tint(new Rgb(0.48f, 0.22f, 1f)).Warm); // Dark+Dark stays indigo
        var (acid, acidWarm) = CogRim.Tint(new Rgb(0.78f, 1f, 0f)); // 0.9.17: Acid's yellow-green edge goes green
        Assert.False(acidWarm);
        Assert.True(acid.G > 0.95f && acid.R < 0.5f);
        Assert.Equal(new Rgb(0.83f, 1f, 0.72f), CogRim.Tint(new Rgb(0.83f, 1f, 0.72f)).Colour); // Air's pale green unchanged
    }

    [Fact]
    public void PopPaysAtLeastTheMinimumTicksOnTheFirstPopOnly()
    {
        // 0.9.17 early-game floor: a fresh cog that counted 2 ticks pops for 7; a full one for its 10; a Chain bounce for its own
        var w = new Wound<object> { Ticks = 2, TickDamage = 85f };
        Assert.Equal(7f * 85f, WoundMath.PopAmount(w, WoundMode.HitTicks, 7), 3);
        w.Ticks = 10;
        Assert.Equal(10f * 85f, WoundMath.PopAmount(w, WoundMode.HitTicks, 7), 3);
        var bounce = new Wound<object> { Ticks = 2, TickDamage = 85f, Depth = 1, Scale = 0.75f };
        Assert.Equal(2f * 85f * 0.75f, WoundMath.PopAmount(bounce, WoundMode.HitTicks, 7), 3);
        Assert.Equal(7f * 85f * 0.75f, WoundMath.PopAmount(bounce, WoundMode.HitTicks, 7, 7), 3); // 0.9.29: Chain PopFloor
        Assert.Equal(7f * 85f, WoundMath.PopAmount(new Wound<object> { Ticks = 2, TickDamage = 85f }, WoundMode.HitTicks, 7, 3), 3); // first pop: its own floor
        Assert.Equal(2f * 85f, WoundMath.PopAmount(new Wound<object> { Ticks = 2, TickDamage = 85f }, WoundMode.HitTicks, 0), 3); // off
        // the floor fades with the party level: full to 6, gone at 12
        Assert.Equal(7, WoundMath.FloorAt(7, 1, 6, 12));
        Assert.Equal(7, WoundMath.FloorAt(7, 6, 6, 12));
        Assert.Equal(4, WoundMath.FloorAt(7, 9, 6, 12)); // 3.5 rounds up
        Assert.Equal(0, WoundMath.FloorAt(7, 12, 6, 12));
        Assert.Equal(0, WoundMath.FloorAt(7, 30, 6, 12));
        Assert.Equal(7, WoundMath.FloorAt(7, 0, 6, 12)); // unknown level: early
    }
}

public class OnePickRedTests
{
    [Xunit.Fact]
    public void ARedLeavesTheShopOncePickedToItsMax()
    {
        int max = SpellBrigadeHourglassMage.Spell.WoundVariants.MaxStacks(SpellBrigadeHourglassMage.Spell.WoundVariants.Overkill);
        Xunit.Assert.Equal(1, max);
        Xunit.Assert.True(SpellBrigadeHourglassMage.Spell.WoundVariants.Offerable(0, max));
        Xunit.Assert.False(SpellBrigadeHourglassMage.Spell.WoundVariants.Offerable(1, max));
        Xunit.Assert.False(SpellBrigadeHourglassMage.Spell.WoundVariants.Offerable(2, max));
        foreach (var v in SpellBrigadeHourglassMage.Spell.WoundVariants.Ours)
            Xunit.Assert.False(SpellBrigadeHourglassMage.Spell.WoundVariants.Offerable(1, SpellBrigadeHourglassMage.Spell.WoundVariants.MaxStacks(v)));
    }

    [Xunit.Fact]
    public void TheWoundHotkeyMovesOffCtrlB()
    {
        Xunit.Assert.Equal("K", SpellBrigadeHourglassMage.Spell.WoundHotkey.Migrate("B"));
        Xunit.Assert.Equal("K", SpellBrigadeHourglassMage.Spell.WoundHotkey.Migrate("b"));
        Xunit.Assert.Equal("K", SpellBrigadeHourglassMage.Spell.WoundHotkey.Migrate(""));
        Xunit.Assert.Equal("K", SpellBrigadeHourglassMage.Spell.WoundHotkey.Migrate(null));
        Xunit.Assert.Equal("J", SpellBrigadeHourglassMage.Spell.WoundHotkey.Migrate(" J "));
    }
}

