using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class EarthAirSyncTests
{
    [Theory]
    [InlineData(101, true, false)]
    [InlineData(102, true, false)]
    [InlineData(103, false, true)]
    [InlineData(104, false, true)]
    [InlineData(107, true, false)]  // Earth + Acid
    [InlineData(111, false, true)]  // Air + Lightning
    [InlineData(115, true, true)]   // Earth + Air
    [InlineData(6, false, false)]
    public void TheElementsModsHalvesAreRecognised(int element, bool earth, bool air)
    {
        Assert.Equal(earth, ModPairs.HasEarth(element));
        Assert.Equal(air, ModPairs.HasAir(element));
    }

    [Fact]
    public void OneEarthBurstAndOneAirLiftPerEnemyPerHalfSecond()
    {
        var c = new ProcCooldown();
        Assert.True(c.Allow(7, (byte)ProcKind.EarthBurst, 0f, 0.5f));
        Assert.False(c.Allow(7, (byte)ProcKind.EarthBurst, 0.3f, 0.5f));
        Assert.True(c.Allow(7, (byte)ProcKind.AirLift, 0.3f, 0.5f));    // another kind
        Assert.True(c.Allow(8, (byte)ProcKind.EarthBurst, 0.3f, 0.5f)); // another enemy
        Assert.True(c.Allow(7, (byte)ProcKind.EarthBurst, 0.5f, 0.5f));
    }

    [Theory]
    [InlineData(ProcKind.EarthBurst, 101, 1f)]
    [InlineData(ProcKind.AirLift, 111, 0.4f)]
    public void EarthAndAirRoundTrip(ProcKind kind, int element, float strength)
    {
        var p = new CogEvent { Kind = CogEventKind.Proc, Enemy = 99, Element = (ushort)element, Flags = (byte)kind, X = strength };
        var back = CogSyncCodec.Decode(CogSyncCodec.Encode(new[] { p }, false))!.Value.Events[0];
        Assert.Equal(p, back);
    }
}
