namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using System.IO;

/// <summary>What a cog-sync event says (0.9.22: host to clients, visual only).</summary>
public enum CogEventKind : byte
{
    /// <summary>A stuck cog as it is now (in a snapshot): enemy, element, fill, where it floats.</summary>
    State = 1,

    /// <summary>A cog just stuck: the stick burst and sound.</summary>
    Stick = 2,

    /// <summary>A cog popped: its ring, sparks, bell (and shake).</summary>
    Pop = 3,

    /// <summary>A cog flying for show to an enemy (Chain bounce, Overkill jump, +1 cog).</summary>
    Flight = 4,

    /// <summary>
    /// 0.9.31: a cog recorded a tick or dealt its small hit (Flags: bit 0 a damage-over-time hit): the client pulses it,
    /// sets its fill and shows the tick (Dark's corruption ticks weren't visible on clients). Visual only.
    /// </summary>
    Tick = 5,

    /// <summary>
    /// 0.9.31: a damage number the host showed for a hit only the host deals (the cogs' small hits, pops, bounces,
    /// bursts, procs): the client shows the game's own popup for it. Enemy, Owner (the player), Radius = the number,
    /// X = the effective damage, Element, Flags (bit 0 a crit), Fill = the game's popup type.
    /// </summary>
    Damage = 6,

    /// <summary>
    /// 0.9.32: an element effect the cogs' own hits put on an enemy on the host (they are local to each machine): the
    /// client applies it to its copy. Element = the effect (6 Acid), Flags = which call (0 poison, 1 weaken),
    /// X = duration, Radius = amount.
    /// </summary>
    Proc = 7,
}

/// <summary>Which damage numbers the host sends its clients (Net.ClientDamageNumbers).</summary>
public enum ClientDamageNumbers
{
    Off,

    /// <summary>The hits only the host deals (the mod's cogs: small hits, pops, Chain arrivals, Explosion, procs).</summary>
    Mod,

    /// <summary>Those, and every hit of a Horatio's bolt as the host saw it (clients may then see some twice).</summary>
    All,
}

/// <summary>One cog-sync event. Positions are world space; Offset is the cog's place relative to its enemy.</summary>
public struct CogEvent
{
    public CogEventKind Kind;
    public ulong Enemy;

    /// <summary>Damage: the player whose hit it was.</summary>
    public ulong Owner;
    public ushort Element;
    public byte Fill;
    public float OffX, OffY, OffZ;
    public float X, Y, Z;

    /// <summary>Pop: bit 0 paid something, bit 1 shake. Flight: 0 Chain, 1 Overkill, 2 +1 cog. Tick: bit 0 a small hit.</summary>
    public byte Flags;

    /// <summary>Pop: the cog's radius.</summary>
    public float Radius;

    public static byte FillByte(float fill) => (byte)Math.Round(Math.Max(0f, Math.Min(1f, float.IsNaN(fill) ? 0f : fill)) * 255f);

    public float FillValue => Fill / 255f;
}

/// <summary>
/// The cog-sync message: protocol byte, a flags byte (bit 0: a full snapshot, cogs not in it are gone), a count, the
/// events. Little-endian, fixed sizes. Decode returns null for another protocol or a broken message.
/// </summary>
public static class CogSyncCodec
{
    /// <summary>2 (0.9.31): the Tick event; a Stick plants the cog at once. 3 (0.9.32): the Proc event.</summary>
    public const byte Protocol = 3;
    public const int MaxEvents = 1024;

    public static byte[] Encode(IReadOnlyList<CogEvent> events, bool fullSnapshot)
    {
        int n = Math.Min(events.Count, MaxEvents);
        using var ms = new MemoryStream(4 + n * 40);
        using var w = new BinaryWriter(ms);
        w.Write(Protocol);
        w.Write((byte)(fullSnapshot ? 1 : 0));
        w.Write((ushort)n);
        for (int i = 0; i < n; i++)
        {
            var e = events[i];
            w.Write((byte)e.Kind);
            switch (e.Kind)
            {
                case CogEventKind.State:
                    w.Write(e.Enemy); w.Write(e.Element); w.Write(e.Fill);
                    w.Write(e.OffX); w.Write(e.OffY); w.Write(e.OffZ);
                    w.Write(e.X); w.Write(e.Y); w.Write(e.Z);
                    break;
                case CogEventKind.Stick:
                    w.Write(e.Enemy); w.Write(e.Element);
                    w.Write(e.X); w.Write(e.Y); w.Write(e.Z);
                    break;
                case CogEventKind.Pop:
                    w.Write(e.Enemy); w.Write(e.Element); w.Write(e.Flags); w.Write(e.Radius);
                    w.Write(e.X); w.Write(e.Y); w.Write(e.Z);
                    break;
                case CogEventKind.Flight:
                    w.Write(e.Enemy); w.Write(e.Flags);
                    w.Write(e.X); w.Write(e.Y); w.Write(e.Z);
                    break;
                case CogEventKind.Tick:
                    w.Write(e.Enemy); w.Write(e.Element); w.Write(e.Fill); w.Write(e.Flags);
                    break;
                case CogEventKind.Damage:
                    w.Write(e.Enemy); w.Write(e.Owner); w.Write(e.Radius); w.Write(e.X); w.Write(e.Element); w.Write(e.Flags); w.Write(e.Fill);
                    break;
                case CogEventKind.Proc:
                    w.Write(e.Enemy); w.Write(e.Element); w.Write(e.Flags); w.Write(e.X); w.Write(e.Radius);
                    break;
                default:
                    throw new ArgumentException($"unknown cog event kind {(int)e.Kind}");
            }
        }

        w.Flush();
        return ms.ToArray();
    }

    public static (List<CogEvent> Events, bool FullSnapshot)? Decode(byte[]? data)
    {
        if (data == null || data.Length < 4 || data[0] != Protocol) return null;
        try
        {
            using var ms = new MemoryStream(data, false);
            using var r = new BinaryReader(ms);
            r.ReadByte();
            bool full = (r.ReadByte() & 1) != 0;
            int n = r.ReadUInt16();
            if (n > MaxEvents) return null;
            var list = new List<CogEvent>(n);
            for (int i = 0; i < n; i++)
            {
                var e = new CogEvent { Kind = (CogEventKind)r.ReadByte() };
                switch (e.Kind)
                {
                    case CogEventKind.State:
                        e.Enemy = r.ReadUInt64(); e.Element = r.ReadUInt16(); e.Fill = r.ReadByte();
                        e.OffX = r.ReadSingle(); e.OffY = r.ReadSingle(); e.OffZ = r.ReadSingle();
                        e.X = r.ReadSingle(); e.Y = r.ReadSingle(); e.Z = r.ReadSingle();
                        break;
                    case CogEventKind.Stick:
                        e.Enemy = r.ReadUInt64(); e.Element = r.ReadUInt16();
                        e.X = r.ReadSingle(); e.Y = r.ReadSingle(); e.Z = r.ReadSingle();
                        break;
                    case CogEventKind.Pop:
                        e.Enemy = r.ReadUInt64(); e.Element = r.ReadUInt16(); e.Flags = r.ReadByte(); e.Radius = r.ReadSingle();
                        e.X = r.ReadSingle(); e.Y = r.ReadSingle(); e.Z = r.ReadSingle();
                        break;
                    case CogEventKind.Flight:
                        e.Enemy = r.ReadUInt64(); e.Flags = r.ReadByte();
                        e.X = r.ReadSingle(); e.Y = r.ReadSingle(); e.Z = r.ReadSingle();
                        break;
                    case CogEventKind.Tick:
                        e.Enemy = r.ReadUInt64(); e.Element = r.ReadUInt16(); e.Fill = r.ReadByte(); e.Flags = r.ReadByte();
                        break;
                    case CogEventKind.Damage:
                        e.Enemy = r.ReadUInt64(); e.Owner = r.ReadUInt64(); e.Radius = r.ReadSingle(); e.X = r.ReadSingle();
                        e.Element = r.ReadUInt16(); e.Flags = r.ReadByte(); e.Fill = r.ReadByte();
                        break;
                    case CogEventKind.Proc:
                        e.Enemy = r.ReadUInt64(); e.Element = r.ReadUInt16(); e.Flags = r.ReadByte(); e.X = r.ReadSingle(); e.Radius = r.ReadSingle();
                        break;
                    default:
                        return null;
                }

                list.Add(e);
            }

            return ms.Position == ms.Length ? (list, full) : null;
        }
        catch (EndOfStreamException)
        {
            return null;
        }
    }

    /// <summary>The handshake: a client with the mod says its protocol; the host only sends to a matching one.</summary>
    public static byte[] Hello() => new[] { Protocol };

    public static bool IsCompatibleHello(byte[]? data) => data != null && data.Length >= 1 && data[0] == Protocol;
}

/// <summary>
/// Client side: the cogs the host says are stuck, by enemy NetworkObjectId, each with its visual
/// (<typeparamref name="T"/>). Pure bookkeeping; the caller makes and removes the visuals.
/// </summary>
public sealed class CogRegistry<T> where T : class
{
    public sealed class Entry
    {
        public T Visual = null!;
        public ulong Enemy;
        public ushort Element;
        public float Fill;
        public float OffX, OffY, OffZ;
        public float X, Y, Z;
    }

    private readonly Dictionary<ulong, Entry> _cogs = new();
    private readonly Dictionary<ulong, float> _poppedAt = new();

    /// <summary>
    /// 0.9.31: for this many seconds after a pop, a snapshot's State for that enemy is ignored (a snapshot sent before
    /// the pop can arrive after it on the unreliable channel); a new Stick lifts it. 0 = off.
    /// </summary>
    public float PopGuard;

    /// <summary>The caller's clock (set before Apply / Take / Plant).</summary>
    public float Now;

    public int Count => _cogs.Count;

    public IEnumerable<Entry> All => _cogs.Values;

    public Entry? Get(ulong enemy) => _cogs.TryGetValue(enemy, out var e) ? e : null;

    /// <summary>
    /// Applies a snapshot's State events: new cogs get a visual from <paramref name="create"/> (null = skip), known ones
    /// are updated (an element change remakes the visual). A full snapshot also removes (and <paramref name="vanish"/>es)
    /// cogs it doesn't list. Returns how many were created.
    /// </summary>
    public int Apply(IEnumerable<CogEvent> events, bool fullSnapshot, Func<CogEvent, T?> create, Action<T> vanish)
    {
        int made = 0;
        var seen = fullSnapshot ? new HashSet<ulong>() : null;
        foreach (var ev in events)
        {
            if (ev.Kind != CogEventKind.State) continue;
            if (Guarded(ev.Enemy)) continue;
            seen?.Add(ev.Enemy);
            if (_cogs.TryGetValue(ev.Enemy, out var e) && e.Element != ev.Element)
            {
                vanish(e.Visual);
                _cogs.Remove(ev.Enemy);
                e = null;
            }

            if (e == null)
            {
                var v = create(ev);
                if (v == null) continue;
                e = new Entry { Visual = v, Enemy = ev.Enemy, Element = ev.Element };
                _cogs[ev.Enemy] = e;
                made++;
            }

            e.Fill = ev.FillValue;
            e.OffX = ev.OffX; e.OffY = ev.OffY; e.OffZ = ev.OffZ;
            e.X = ev.X; e.Y = ev.Y; e.Z = ev.Z;
        }

        if (seen != null)
        {
            List<ulong>? gone = null;
            foreach (var k in _cogs.Keys)
                if (!seen.Contains(k))
                    (gone ??= new List<ulong>()).Add(k);
            if (gone != null)
                foreach (var k in gone)
                {
                    vanish(_cogs[k].Visual);
                    _cogs.Remove(k);
                }
        }

        return made;
    }

    private bool Guarded(ulong enemy)
    {
        if (PopGuard <= 0f || !_poppedAt.TryGetValue(enemy, out var at)) return false;
        if (Now - at < PopGuard) return true;
        _poppedAt.Remove(enemy);
        return false;
    }

    /// <summary>A pop: removes the enemy's cog and returns it (null when there was none here).</summary>
    public Entry? Take(ulong enemy)
    {
        if (PopGuard > 0f)
        {
            _poppedAt[enemy] = Now;
            if (_poppedAt.Count > 2048) _poppedAt.Clear();
        }

        if (!_cogs.TryGetValue(enemy, out var e)) return null;
        _cogs.Remove(enemy);
        return e;
    }

    /// <summary>
    /// 0.9.31: a Stick plants the cog at once (not at the next snapshot), fill 0, at the host's place and
    /// <paramref name="off"/> from its enemy. A cog already there is kept. Returns the entry, or null when none was made.
    /// </summary>
    public Entry? Plant(CogEvent stick, (float X, float Y, float Z) off, Func<CogEvent, T?> create)
    {
        _poppedAt.Remove(stick.Enemy);
        if (_cogs.TryGetValue(stick.Enemy, out var e)) return e;
        var v = create(stick);
        if (v == null) return null;
        e = new Entry
        {
            Visual = v, Enemy = stick.Enemy, Element = stick.Element, Fill = 0f, OffX = off.X, OffY = off.Y, OffZ = off.Z,
            X = stick.X, Y = stick.Y, Z = stick.Z,
        };
        _cogs[stick.Enemy] = e;
        return e;
    }

    /// <summary>0.9.31: a Tick: the cog's fill as the host has it now (never backwards). Null when there is no cog here.</summary>
    public Entry? Tick(CogEvent tick)
    {
        if (!_cogs.TryGetValue(tick.Enemy, out var e)) return null;
        e.Fill = Math.Max(e.Fill, tick.FillValue);
        return e;
    }

    /// <summary>0.9.31: a cog whose enemy is gone here (despawned or pooled): removed without a pop.</summary>
    public Entry? Drop(ulong enemy)
    {
        if (!_cogs.TryGetValue(enemy, out var e)) return null;
        _cogs.Remove(enemy);
        return e;
    }

    public List<T> Clear()
    {
        var all = new List<T>();
        foreach (var e in _cogs.Values) all.Add(e.Visual);
        _cogs.Clear();
        return all;
    }
}
