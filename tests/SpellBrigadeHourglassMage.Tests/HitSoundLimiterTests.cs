using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class HitSoundLimiterTests
{
    [Fact]
    public void ManyCogsTickingAreThinnedToTheLimit()
    {
        var l = new HitSoundLimiter();
        int played = 0;
        // 30 cogs each hitting every 0.5 s for 10 s at 60 fps: 60 hits a second on offer
        for (int frame = 0; frame < 600; frame++)
        {
            float now = frame / 60f;
            for (int cog = 0; cog < 30; cog++)
                if ((frame + cog) % 30 == 0) l.Offer(cog, 0f, 0f, cog * cog, now);
            if (l.TryTake(now, 4f, out _, out _, out _)) played++;
        }

        Assert.InRange(played, 38, 40); // 4 a second over 10 s
    }

    [Fact]
    public void TheClosestHitWinsAndTheNewestOnATie()
    {
        var l = new HitSoundLimiter();
        l.Offer(1f, 0f, 0f, 9f, 0f);
        l.Offer(2f, 0f, 0f, 1f, 0.01f);   // closer: wins
        l.Offer(3f, 0f, 0f, 25f, 0.02f);  // farther: ignored
        Assert.True(l.TryTake(0.02f, 4f, out var x, out _, out _));
        Assert.Equal(2f, x);

        l.Offer(4f, 0f, 0f, 1f, 0.1f);
        l.Offer(5f, 0f, 0f, 1f, 0.15f);   // same distance, newer: wins
        Assert.False(l.TryTake(0.15f, 4f, out _, out _, out _)); // not yet its turn (0.25 s apart)
        Assert.True(l.TryTake(0.27f, 4f, out x, out _, out _));
        Assert.Equal(5f, x);
    }

    [Fact]
    public void AnOldHitIsDroppedAndZeroMeansSilent()
    {
        var l = new HitSoundLimiter();
        l.Offer(1f, 0f, 0f, 0f, 0f);
        Assert.False(l.TryTake(HitSoundLimiter.MaxAge + 0.05f, 4f, out _, out _, out _));
        Assert.False(l.HasPending);

        l.Offer(1f, 0f, 0f, 0f, 1f);
        Assert.False(l.TryTake(1f, 0f, out _, out _, out _));
    }

    [Fact]
    public void AStaleCloseHitDoesNotBlockAFreshFarOne()
    {
        var l = new HitSoundLimiter();
        l.Offer(1f, 0f, 0f, 0f, 0f);
        l.Offer(2f, 0f, 0f, 100f, 0.5f);
        Assert.True(l.TryTake(0.5f, 4f, out var x, out _, out _));
        Assert.Equal(2f, x);
    }
}
