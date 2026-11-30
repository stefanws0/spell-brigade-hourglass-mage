namespace SpellBrigadeHourglassMage.Tests;

using System.Collections.Generic;
using System.Linq;
using SpellBrigadeHourglassMage.Spell;
using Xunit;

/// <summary>0.9.22: the stuck-cog sync's message and the client's cog registry (live co-op can't be tested here).</summary>
public class CogSyncTests
{
    private static CogEvent State(ulong id, ushort el = 3, float fill = 0.5f) => new()
    {
        Kind = CogEventKind.State, Enemy = id, Element = el, Fill = CogEvent.FillByte(fill),
        OffX = 0.1f, OffY = 2.2f, OffZ = -0.3f, X = 10f, Y = 2.5f, Z = -4f,
    };

    [Fact]
    public void EveryKindRoundTrips()
    {
        var events = new List<CogEvent>
        {
            State(77),
            new() { Kind = CogEventKind.Stick, Enemy = ulong.MaxValue - 1, Element = 101, X = 1f, Y = 2f, Z = 3f },
            new() { Kind = CogEventKind.Pop, Enemy = 5, Element = 15, Flags = 3, Radius = 0.42f, X = -1f, Y = 0f, Z = 9.5f },
            new() { Kind = CogEventKind.Flight, Enemy = 6, Flags = 2, X = 4f, Y = 0.8f, Z = 4f },
        };
        var data = CogSyncCodec.Encode(events, fullSnapshot: true);
        var back = CogSyncCodec.Decode(data);
        Assert.NotNull(back);
        Assert.True(back!.Value.FullSnapshot);
        Assert.Equal(events, back.Value.Events);
    }

    [Fact]
    public void FillIsAByteAndClamped()
    {
        Assert.Equal(0, CogEvent.FillByte(-1f));
        Assert.Equal(255, CogEvent.FillByte(2f));
        Assert.Equal(0, CogEvent.FillByte(float.NaN));
        Assert.Equal(0.5f, new CogEvent { Fill = CogEvent.FillByte(0.5f) }.FillValue, 2);
    }

    [Fact]
    public void BrokenOrForeignMessagesAreRejected()
    {
        var data = CogSyncCodec.Encode(new[] { State(1), State(2) }, false);
        Assert.Null(CogSyncCodec.Decode(null));
        Assert.Null(CogSyncCodec.Decode(new byte[] { 1, 0 }));
        Assert.Null(CogSyncCodec.Decode(data.Take(data.Length - 3).ToArray())); // truncated
        Assert.Null(CogSyncCodec.Decode(data.Concat(new byte[] { 0 }).ToArray())); // trailing junk
        var other = (byte[])data.Clone();
        other[0] = 99; // another protocol
        Assert.Null(CogSyncCodec.Decode(other));
        var badKind = CogSyncCodec.Encode(new[] { State(1) }, false);
        badKind[4] = 42;
        Assert.Null(CogSyncCodec.Decode(badKind));
        Assert.True(CogSyncCodec.IsCompatibleHello(CogSyncCodec.Hello()));
        Assert.False(CogSyncCodec.IsCompatibleHello(new byte[] { 0 }));
        Assert.False(CogSyncCodec.IsCompatibleHello(new byte[0]));
    }

    [Fact]
    public void AnEmptyEventsMessageIsSmall()
    {
        var data = CogSyncCodec.Encode(new List<CogEvent>(), false);
        Assert.Equal(4, data.Length);
        Assert.Empty(CogSyncCodec.Decode(data)!.Value.Events);
    }

    private sealed class Fake
    {
        public ulong Id;
        public bool Gone;
    }

    [Fact]
    public void SnapshotsCreateUpdateAndRemoveCogs()
    {
        var reg = new CogRegistry<Fake>();
        var made = new List<Fake>();
        Fake Make(CogEvent e) { var f = new Fake { Id = e.Enemy }; made.Add(f); return f; }
        void Vanish(Fake f) => f.Gone = true;

        Assert.Equal(2, reg.Apply(new[] { State(1), State(2) }, true, Make, Vanish));
        Assert.Equal(2, reg.Count);
        // the same cogs again, fuller: updated, nothing new
        Assert.Equal(0, reg.Apply(new[] { State(1, fill: 0.9f), State(2) }, true, Make, Vanish));
        Assert.Equal(0.9f, reg.Get(1)!.Fill, 2);
        Assert.Equal(2.2f, reg.Get(1)!.OffY, 4);
        // a full snapshot without 2: it vanishes
        reg.Apply(new[] { State(1) }, true, Make, Vanish);
        Assert.Null(reg.Get(2));
        Assert.True(made.Single(f => f.Id == 2).Gone);
        // a partial message never removes
        reg.Apply(new[] { State(3) }, false, Make, Vanish);
        Assert.Equal(2, reg.Count);
    }

    [Fact]
    public void AnElementChangeRemakesTheCogAndANullVisualIsSkipped()
    {
        var reg = new CogRegistry<Fake>();
        var first = new Fake();
        reg.Apply(new[] { State(1, el: 3) }, true, _ => first, f => f.Gone = true);
        var second = new Fake();
        reg.Apply(new[] { State(1, el: 10) }, true, _ => second, f => f.Gone = true);
        Assert.True(first.Gone);
        Assert.Same(second, reg.Get(1)!.Visual);
        Assert.Equal(0, reg.Apply(new[] { State(9) }, false, _ => null, f => f.Gone = true));
        Assert.Null(reg.Get(9));
    }

    [Fact]
    public void APopTakesTheCogOnce()
    {
        var reg = new CogRegistry<Fake>();
        reg.Apply(new[] { State(1) }, true, e => new Fake { Id = e.Enemy }, f => f.Gone = true);
        Assert.NotNull(reg.Take(1));
        Assert.Null(reg.Take(1));
        Assert.Equal(0, reg.Count);
        reg.Apply(new[] { State(4), State(5) }, true, e => new Fake { Id = e.Enemy }, f => f.Gone = true);
        Assert.Equal(2, reg.Clear().Count);
        Assert.Equal(0, reg.Count);
    }
}
