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
}

/// <summary>One cog-sync event. Positions are world space; Offset is the cog's place relative to its enemy.</summary>
public struct CogEvent
{
    public CogEventKind Kind;
    public ulong Enemy;
    public ushort Element;
    public byte Fill;
    public float OffX, OffY, OffZ;
    public float X, Y, Z;

    /// <summary>Pop: bit 0 paid something, bit 1 shake. Flight: 0 Chain, 1 Overkill, 2 +1 cog.</summary>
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
    public const byte Protocol = 1;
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

    /// <summary>A pop: removes the enemy's cog and returns it (null when there was none here).</summary>
    public Entry? Take(ulong enemy)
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
