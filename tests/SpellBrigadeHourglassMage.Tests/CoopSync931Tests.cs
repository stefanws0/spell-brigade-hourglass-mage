namespace SpellBrigadeHourglassMage.Tests;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Spell;
using Xunit;
using Xunit.Abstractions;

/// <summary>0.9.31: the co-op cog sync's fixes (plant at once, ticks, live-id mapping, Delta snapshots) and the ally cogs' rules.</summary>
public class CoopSync931Tests
{
    private readonly ITestOutputHelper _out;

    public CoopSync931Tests(ITestOutputHelper output) => _out = output;

    private sealed class Fake
    {
        public ulong Id;
        public bool Gone;
    }

    private static CogEvent State(ulong id, float fill, ushort el = 15) => new()
    {
        Kind = CogEventKind.State, Enemy = id, Element = el, Fill = CogEvent.FillByte(fill),
        OffX = 0.1f, OffY = 2.2f, OffZ = -0.3f, X = 10f, Y = 2.5f, Z = -4f,
    };

    private static CogEvent Stick(ulong id) => new() { Kind = CogEventKind.Stick, Enemy = id, Element = 15, X = 1f, Y = 3f, Z = 2f };

    [Fact]
    public void TheTickRoundTripsAndTheProtocolMoved()
    {
        var tick = new CogEvent { Kind = CogEventKind.Tick, Enemy = 4242, Element = 15, Fill = 128, Flags = 1 };
        var back = CogSyncCodec.Decode(CogSyncCodec.Encode(new[] { tick }, false));
        Assert.NotNull(back);
        Assert.Equal(tick, back!.Value.Events[0]);
        Assert.Equal(3, CogSyncCodec.Protocol);
        Assert.False(CogSyncCodec.IsCompatibleHello(new byte[] { 1 })); // a 0.9.30 client: no cogs, nothing breaks
    }

    [Fact]
    public void AStickPlantsTheCogAtOnceAndTicksFillIt()
    {
        var reg = new CogRegistry<Fake>();
        var e = reg.Plant(Stick(7), (0f, 2.4f, 0f), ev => new Fake { Id = ev.Enemy });
        Assert.NotNull(e);
        Assert.Equal(1, reg.Count);
        Assert.Equal(0f, e!.Fill);
        reg.Tick(new CogEvent { Kind = CogEventKind.Tick, Enemy = 7, Fill = CogEvent.FillByte(0.4f) });
        Assert.Equal(0.4f, reg.Get(7)!.Fill, 2);
        reg.Tick(new CogEvent { Kind = CogEventKind.Tick, Enemy = 7, Fill = CogEvent.FillByte(0.2f) }); // never backwards
        Assert.Equal(0.4f, reg.Get(7)!.Fill, 2);
        Assert.Null(reg.Tick(new CogEvent { Kind = CogEventKind.Tick, Enemy = 8 }));
        // the snapshot that follows keeps the same visual
        int made = reg.Apply(new[] { State(7, 0.5f) }, true, ev => new Fake { Id = ev.Enemy }, f => f.Gone = true);
        Assert.Equal(0, made);
    }

    [Fact]
    public void ALateSnapshotNeverBringsAPoppedCogBack()
    {
        var reg = new CogRegistry<Fake> { PopGuard = 1f, Now = 10f };
        reg.Plant(Stick(7), (0f, 0f, 0f), ev => new Fake { Id = ev.Enemy });
        reg.Take(7); // popped (reliable)
        reg.Now = 10.3f; // a snapshot sent before the pop arrives after it (unreliable)
        Assert.Equal(0, reg.Apply(new[] { State(7, 0.9f) }, true, ev => new Fake { Id = ev.Enemy }, f => f.Gone = true));
        Assert.Equal(0, reg.Count);
        // a new stick on the same id (a pooled enemy, or a new cog) lifts the guard at once
        Assert.NotNull(reg.Plant(Stick(7), (0f, 0f, 0f), ev => new Fake { Id = ev.Enemy }));
        reg.Take(7);
        reg.Now = 11.5f; // and the guard runs out
        Assert.Equal(1, reg.Apply(new[] { State(7, 0.1f) }, true, ev => new Fake { Id = ev.Enemy }, f => f.Gone = true));
    }

    [Fact]
    public void CogsFollowTheirOwnIdsWhateverTheOrder()
    {
        var reg = new CogRegistry<Fake>();
        reg.Apply(new[] { State(1, 0.2f), State(2, 0.6f) }, true, ev => new Fake { Id = ev.Enemy }, f => f.Gone = true);
        reg.Apply(new[] { State(2, 0.7f), State(1, 0.3f) }, true, ev => new Fake { Id = ev.Enemy }, f => f.Gone = true); // reordered
        Assert.Equal(1UL, reg.Get(1)!.Visual.Id);
        Assert.Equal(0.3f, reg.Get(1)!.Fill, 2);
        Assert.Equal(2UL, reg.Get(2)!.Visual.Id);
        Assert.Equal(0.7f, reg.Get(2)!.Fill, 2);
        var dropped = reg.Drop(2); // its enemy is gone here
        Assert.True(dropped != null && reg.Get(2) == null && reg.Count == 1);
    }

    [Fact]
    public void APooledEnemyWithAnOldIdNeverWinsOverTheLiveOne()
    {
        // the bug: enemy A (id 5) was pooled (inactive, despawned) but stays in the enemy list with id 5; enemy B is now
        // spawned with id 5. Whatever the list order, the cog with id 5 must follow B.
        foreach (var order in new[] { new[] { "A", "B" }, new[] { "B", "A" } })
        {
            var idx = new NetIdIndex<string>();
            foreach (var n in order)
                if (n == "A") idx.Add(5, "A", spawned: false, active: false);
                else idx.Add(5, "B", spawned: true, active: true);
            Assert.Equal("B", idx.Get(5));
        }

        var only = new NetIdIndex<string>();
        Assert.False(only.Add(9, "pooled", spawned: true, active: false));
        Assert.Null(only.Get(9)); // its cog is then dropped instead of following a hidden enemy
    }

    /// <summary>
    /// The bytes the host sends one client for its cogs' state, before (Legacy: a full snapshot every 0.1 s) and after
    /// (Delta). A 60 s fight: ~4 plants a second, each cog lives 4 s, gets a tick every 0.5 s, so ~16 cogs at a time.
    /// </summary>
    [Fact]
    public void DeltaSendsAFractionOfTheBytes()
    {
        long legacy = Simulate(CogSyncMode.Legacy, out int legacyMsgs);
        long delta = Simulate(CogSyncMode.Delta, out int deltaMsgs);
        _out.WriteLine($"state bytes/s to one client: Legacy {legacy / 60.0:0} ({legacyMsgs / 60.0:0.#} msg/s), Delta {delta / 60.0:0} ({deltaMsgs / 60.0:0.#} msg/s)");
        Assert.True(delta * 3 < legacy, $"Delta {delta} vs Legacy {legacy}");
        Assert.True(legacyMsgs >= 540, $"Legacy sent {legacyMsgs} messages in 60 s");
    }

    private static long Simulate(CogSyncMode mode, out int messages)
    {
        var gate = new CogSnapshotGate { Mode = mode };
        var cogs = new Dictionary<ulong, (float Born, int Ticks)>();
        ulong next = 100;
        long bytes = 0;
        messages = 0;
        float nextPlant = 0f, nextCheck = 0f;
        const float dt = 1f / 60f;
        bool delta = mode == CogSyncMode.Delta;
        var pendingTicks = new List<CogEvent>();
        float nextTicks = 0f;
        for (int frame = 0; frame < 60 * 60; frame++)
        {
            float t = frame * dt;
            while (t >= nextPlant)
            {
                cogs[next] = (t, 0);
                if (delta) gate.Announce(next, 0); // the Stick (sent in both modes, not counted)
                next++;
                nextPlant += 0.237f; // ~4 a second, off the frame grid so ticks scatter
            }

            var dead = new List<ulong>();
            foreach (var kv in cogs)
                if (t - kv.Value.Born >= 4f) dead.Add(kv.Key);
            foreach (var k in dead) cogs.Remove(k);

            // Delta: each new tick is a Tick event (one unreliable message a frame for all of them)
            var ticks = pendingTicks;
            foreach (var k in new List<ulong>(cogs.Keys))
            {
                var c = cogs[k];
                int now = (int)((t - c.Born) / 0.5f);
                if (now == c.Ticks) continue;
                cogs[k] = (c.Born, now);
                if (!delta) continue;
                var tick = new CogEvent { Kind = CogEventKind.Tick, Enemy = k, Element = 15, Fill = CogEvent.FillByte(Math.Min(1f, now / 10f)) };
                gate.Announce(k, tick.Fill);
                ticks.Add(tick);
            }

            bool snapshot = false;
            var state = new List<CogEvent>();
            if (!delta || t >= nextCheck)
            {
                nextCheck = t + 0.1f;
                foreach (var kv in cogs) state.Add(State(kv.Key, Math.Min(1f, kv.Value.Ticks / 10f)));
                snapshot = gate.ShouldSend(t, state);
            }

            // the ticks go out at most every 0.1 s (with the state when it goes)
            if (!snapshot && (ticks.Count == 0 || t < nextTicks)) continue;
            nextTicks = t + 0.1f;
            var msg = new List<CogEvent>(ticks);
            ticks.Clear();
            if (snapshot) msg.AddRange(state);
            if (msg.Count == 0 && !snapshot) continue;
            bytes += CogSyncCodec.Encode(msg, snapshot).Length + 3;
            messages++;
        }

        return bytes;
    }

    [Fact]
    public void DeltaKeepsQuietWithoutCogsAndKeepsAliveWithThem()
    {
        var gate = new CogSnapshotGate();
        var none = new List<CogEvent>();
        Assert.False(gate.ShouldSend(0f, none)); // never anything without cogs
        var one = new List<CogEvent> { State(1, 0.1f) };
        Assert.True(gate.ShouldSend(1f, one)); // the first state (forced)
        Assert.False(gate.ShouldSend(1.3f, one)); // nothing changed
        Assert.True(gate.ShouldSend(2.5f, one)); // keep-alive at 1.5 s
        var grown = new List<CogEvent> { State(1, 0.5f) };
        Assert.False(gate.ShouldSend(2.6f, grown)); // changed, but at most 5 a second
        Assert.True(gate.ShouldSend(2.7f, grown));
        Assert.True(gate.ShouldSend(2.9f, none)); // one empty state clears the clients...
        Assert.False(gate.ShouldSend(5f, none)); // ...then nothing
        gate.Force(); // a new client with no cogs around: still nothing to send
        Assert.False(gate.ShouldSend(5.1f, none));
    }

    [Fact]
    public void OnlyRealFriendlyFireFromABoltPlantsACog()
    {
        // Horatio (1) hits teammate (2) with Borrowed Time for 40: a cog
        Assert.Equal(AllyRules.HitKind.Bolt, AllyRules.Classify(true, 1, 2, true, true, false, 40f));
        // friendly fire off, dodged, or "heals instead": no health lost, nothing
        Assert.Equal(AllyRules.HitKind.None, AllyRules.Classify(true, 1, 2, true, true, false, 0f));
        // never on Horatio himself
        Assert.Equal(AllyRules.HitKind.None, AllyRules.Classify(true, 1, 1, true, true, false, 40f));
        // the cog's own small hit or pop is never counted again
        Assert.Equal(AllyRules.HitKind.None, AllyRules.Classify(true, 1, 2, true, true, true, 40f));
        // enemies' damage is not the cog's business
        Assert.Equal(AllyRules.HitKind.None, AllyRules.Classify(false, 0, 2, false, false, false, 40f));
        // another teammate's spell (or a non-Horatio Orb) only records on a cog already there
        Assert.Equal(AllyRules.HitKind.Record, AllyRules.Classify(true, 3, 2, false, false, false, 25f));
        Assert.Equal(AllyRules.HitKind.Record, AllyRules.Classify(true, 3, 2, true, false, false, 25f));
        Assert.Equal(AllyRules.HitKind.None, AllyRules.Classify(true, 1, 2, true, true, false, float.NaN));
    }

    [Fact]
    public void TheAllyMessagesRoundTripAndRefuseJunk()
    {
        var hit = AllyCodec.DecodeHit(AllyCodec.EncodeHit(2, 1, 40.5f, 15, true));
        Assert.Equal((2UL, 1UL, 40.5f, (ushort)15, true), hit);
        var strike = AllyCodec.DecodeStrike(AllyCodec.EncodeStrike(2, 1, 120f, 3, true, 12.5f));
        Assert.Equal((2UL, 1UL, 120f, (ushort)3, true, 12.5f), strike);
        Assert.Null(AllyCodec.DecodeHit(null));
        Assert.Null(AllyCodec.DecodeHit(AllyCodec.EncodeHit(2, 1, -1f, 15, true)));
        Assert.Null(AllyCodec.DecodeStrike(AllyCodec.EncodeHit(2, 1, 40f, 15, true)));
        var bad = AllyCodec.EncodeStrike(2, 1, 120f, 3, false, 0f);
        bad[0] = 7;
        Assert.Null(AllyCodec.DecodeStrike(bad));
    }

    [Fact]
    public void ADamageNumberRoundTrips()
    {
        var d = new CogEvent { Kind = CogEventKind.Damage, Enemy = 77, Owner = 3, Radius = 412f, X = 409.5f, Element = 15, Flags = 1, Fill = 2 };
        var back = CogSyncCodec.Decode(CogSyncCodec.Encode(new[] { d }, false));
        Assert.Equal(d, back!.Value.Events[0]);
    }

    [Fact]
    public void ClientsGetTheNumbersOnlyTheHostCouldShow()
    {
        Assert.True(PopupRules.Send(ClientDamageNumbers.Mod, hostOnly: true, bolt: false));   // a pop, a small hit, a burst
        Assert.False(PopupRules.Send(ClientDamageNumbers.Mod, hostOnly: false, bolt: true));  // the bolt: the client shows its own
        Assert.True(PopupRules.Send(ClientDamageNumbers.All, hostOnly: false, bolt: true));
        Assert.False(PopupRules.Send(ClientDamageNumbers.All, hostOnly: false, bolt: false)); // other spells: never
        Assert.False(PopupRules.Send(ClientDamageNumbers.Off, hostOnly: true, bolt: true));
    }

    [Fact]
    public void AnAcidProcRoundTrips()
    {
        var p = new CogEvent { Kind = CogEventKind.Proc, Enemy = 91, Element = 6, Flags = 1, X = 3.5f, Radius = 0.25f };
        var back = CogSyncCodec.Decode(CogSyncCodec.Encode(new[] { p }, false));
        Assert.Equal(p, back!.Value.Events[0]);
    }

    [Fact]
    public void ADamageNumberKeepsItsHostOnlyFlag()
    {
        // 0.9.32: bit 1 marks a hit only the host simulates (the client plays its crit sound)
        var d = new CogEvent { Kind = CogEventKind.Damage, Enemy = 5, Owner = 0, Radius = 80f, X = 80f, Element = 6, Flags = 3, Fill = 0 };
        var back = CogSyncCodec.Decode(CogSyncCodec.Encode(new[] { d }, false))!.Value.Events[0];
        Assert.Equal(3, back.Flags & 3);
    }

    [Theory]
    [InlineData(ProcKind.IceChill, 2, 1.5f, 0.3f)]
    [InlineData(ProcKind.IceFreeze, 2, 2f, 1f)]
    [InlineData(ProcKind.FireBurn, 1, 3f, 0f)]       // FireDouble, 3 s of burn
    [InlineData(ProcKind.DarkFactor, 1, 0.65f, 0f)]  // AttackOtherEnemies
    [InlineData(ProcKind.DarkHit, 5, 1f, 0f)]
    [InlineData(ProcKind.LightningHit, 3, 1f, 0f)]
    public void EveryElementsProcRoundTrips(ProcKind kind, int element, float x, float amount)
    {
        var p = new CogEvent { Kind = CogEventKind.Proc, Enemy = 4242, Element = (ushort)element, Flags = (byte)kind, X = x, Radius = amount };
        var back = CogSyncCodec.Decode(CogSyncCodec.Encode(new[] { p }, false))!.Value.Events[0];
        Assert.Equal(p, back);
        Assert.Equal(kind, (ProcKind)back.Flags);
    }

    [Fact]
    public void ACorruptionLookIsSentOnChangeAndFollowedToZero()
    {
        Assert.True(DarkRules.Send(false, 0f, 0, 0.2f, 0));    // a mod hit starts it
        Assert.False(DarkRules.Send(false, 0f, 0, 0f, 0));     // nothing to show
        Assert.False(DarkRules.Send(true, 0.2f, 0, 0.23f, 0)); // a small step: quiet
        Assert.True(DarkRules.Send(true, 0.2f, 0, 0.26f, 0));
        Assert.True(DarkRules.Send(true, 0.9f, 0, 0.9f, 1));   // the state turned
        Assert.True(DarkRules.Send(true, 0.03f, 0, 0f, 0));    // decayed away: the last one goes
    }

    [Fact]
    public void OnlyTheModsOwnAcidGoesToClients()
    {
        Assert.True(ProcRules.Forward(isHost: true, hasClients: true, modHit: true));   // a cog's proc, a pop, a Chain arrival
        Assert.False(ProcRules.Forward(isHost: true, hasClients: true, modHit: false)); // a bolt: every machine applies its own
        Assert.False(ProcRules.Forward(isHost: true, hasClients: false, modHit: true));
        Assert.False(ProcRules.Forward(isHost: false, hasClients: true, modHit: true));
    }
}
