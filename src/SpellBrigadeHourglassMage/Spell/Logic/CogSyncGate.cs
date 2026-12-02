namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;

/// <summary>How the host sends the stuck cogs' state to clients (Net.CogSyncMode).</summary>
public enum CogSyncMode
{
    /// <summary>0.9.31: snapshots only when the cogs changed (at most MaxRate a second), a slow keep-alive, none without cogs.</summary>
    Delta,

    /// <summary>0.9.22-0.9.30: a full snapshot 10 times a second, reliable.</summary>
    Legacy,
}

/// <summary>
/// 0.9.31 (co-op lag on an Epic relay: a reliable snapshot to every client 10 times a second): decides when the host
/// sends a snapshot. Plants, pops and ticks (with the fill) go as their own events, so the state is only the slow
/// correction. Delta sends it when something changed that no event told the clients: a cog under an id no Stick
/// announced (Overkill's jump), another element, its place moved by <see cref="MoveStep"/> m, or its fill off by
/// <see cref="FillStep"/> (of 255: a lost tick); at most every <see cref="MinInterval"/> s. Else a keep-alive every
/// <see cref="KeepAlive"/> s while there are cogs; one empty snapshot when the last cog is gone, then nothing. Pure, tested.
/// </summary>
public sealed class CogSnapshotGate
{
    public CogSyncMode Mode = CogSyncMode.Delta;
    public float LegacyInterval = 0.1f;
    public float MinInterval = 0.2f;
    public float KeepAlive = 1.5f;
    public int FillStep = 64;
    public float MoveStep = 0.25f;

    private readonly Dictionary<ulong, CogEvent> _sent = new();
    private readonly Dictionary<ulong, byte> _announced = new();
    private float _lastSent = float.NegativeInfinity;
    private bool _force = true;

    /// <summary>A new client: the next check sends at once.</summary>
    public void Force() => _force = true;

    /// <summary>A Stick (or a Tick, with its fill) told the clients about this cog: no state needed for it.</summary>
    public void Announce(ulong id, byte fill)
    {
        _announced[id] = fill;
        if (_announced.Count > 4096) _announced.Clear();
    }

    public void Reset()
    {
        _sent.Clear();
        _announced.Clear();
        _lastSent = float.NegativeInfinity;
        _force = true;
    }

    /// <summary>True when <paramref name="state"/> (the State events now) should go out at <paramref name="now"/>; it is then counted as sent.</summary>
    public bool ShouldSend(float now, IReadOnlyList<CogEvent> state)
    {
        bool send;
        if (now < _lastSent) _lastSent = float.NegativeInfinity; // the clock went back (a new run)
        if (Mode == CogSyncMode.Legacy) send = _force || now - _lastSent >= LegacyInterval;
        else if (state.Count == 0) send = _sent.Count > 0; // one empty snapshot clears the clients, then nothing
        else if (_force) send = true;
        else if (now - _lastSent >= KeepAlive) send = true;
        else send = now - _lastSent >= MinInterval && Changed(state);
        if (!send) return false;
        _force = false;
        _lastSent = now;
        _sent.Clear();
        _announced.Clear();
        foreach (var e in state) _sent[e.Enemy] = e;
        return true;
    }

    private bool Changed(IReadOnlyList<CogEvent> state)
    {
        foreach (var e in state)
        {
            bool known = _sent.TryGetValue(e.Enemy, out var was);
            bool told = _announced.TryGetValue(e.Enemy, out var toldFill);
            if (!known && !told) return true; // a cog the clients never heard of
            if (!known)
            {
                if (Math.Abs(toldFill - e.Fill) >= FillStep) return true;
                continue;
            }

            int clientFill = told ? toldFill : was.Fill;
            if (was.Element != e.Element || Math.Abs(clientFill - e.Fill) >= FillStep) return true;
            float dx = was.OffX - e.OffX, dy = was.OffY - e.OffY, dz = was.OffZ - e.OffZ;
            if (dx * dx + dy * dy + dz * dz >= MoveStep * MoveStep) return true;
        }

        return false;
    }
}

/// <summary>
/// 0.9.31 (Stefan, client: a hit on a 2nd enemy showed its cog over the FIRST one): the enemies a client can map a
/// host's network id to. Only live ones count: a pooled enemy that is inactive or not spawned keeps its old id and must
/// never win over the live one that has it now; among live duplicates the last seen wins. Pure, tested.
/// </summary>
public sealed class NetIdIndex<T> where T : class
{
    private readonly Dictionary<ulong, T> _map = new();

    public int Count => _map.Count;

    public void Clear() => _map.Clear();

    /// <summary>Adds <paramref name="item"/> under <paramref name="id"/> when it is live (spawned and active); false when skipped.</summary>
    public bool Add(ulong id, T item, bool spawned, bool active)
    {
        if (!spawned || !active) return false;
        _map[id] = item;
        return true;
    }

    public T? Get(ulong id) => _map.TryGetValue(id, out var t) ? t : null;
}

/// <summary>0.9.32: the element effects the host forwards (a Proc event's Flags; see ProcSync).</summary>
public enum ProcKind : byte
{
    AcidPoison = 0,
    AcidWeaken = 1,
    IceChill = 2,
    IceFreeze = 3,
    FireBurn = 4,
    DarkFactor = 5,
    DarkHit = 6,
    LightningHit = 7,
    EarthBurst = 8,
    AirLift = 9,
}

/// <summary>0.9.32: at most one forwarded effect per key (enemy and kind) per <c>gap</c> seconds. Pure, tested.</summary>
public sealed class ProcCooldown
{
    private readonly System.Collections.Generic.Dictionary<(ulong, byte), float> _at = new();

    public bool Allow(ulong enemy, byte kind, float now, float gap)
    {
        var key = (enemy, kind);
        if (_at.TryGetValue(key, out var last) && now >= last && now - last < gap) return false;
        if (_at.Count > 1024) _at.Clear();
        _at[key] = now;
        return true;
    }
}

/// <summary>0.9.32: when the host sends a corruption look's new factor (it changes every frame while it decays). Pure, tested.</summary>
public static class DarkRules
{
    public const float Step = 0.05f;

    /// <param name="tracked">This enemy's look was sent before (so its decay follows, hit or not).</param>
    public static bool Send(bool tracked, float lastFactor, int lastState, float factor, int state)
    {
        if (!tracked) return factor > 0f;
        if (state != lastState || factor <= 0f) return true;
        return System.Math.Abs(factor - lastFactor) >= Step;
    }
}

/// <summary>0.9.32: when the host forwards an element effect to clients. Pure, tested.</summary>
public static class ProcRules
{
    /// <param name="modHit">The effect comes from the mod's own hit (a cog's small hit or proc, a pop, a Chain arrival):
    /// those run on the host alone; a bolt's own hit is simulated (and shown) on every machine.</param>
    public static bool Forward(bool isHost, bool hasClients, bool modHit) => isHost && hasClients && modHit;
}

/// <summary>0.9.31: which damage numbers the host forwards to clients (Net.ClientDamageNumbers). Pure, tested.</summary>
public static class PopupRules
{
    /// <param name="hostOnly">A hit only the host deals (the cogs' small hits, pops, bounces, bursts, procs).</param>
    /// <param name="bolt">A Horatio's Borrowed Time bolt hit (clients simulate it and show their own number).</param>
    public static bool Send(ClientDamageNumbers mode, bool hostOnly, bool bolt) =>
        mode switch
        {
            ClientDamageNumbers.Mod => hostOnly,
            ClientDamageNumbers.All => hostOnly || bolt,
            _ => false,
        };
}
