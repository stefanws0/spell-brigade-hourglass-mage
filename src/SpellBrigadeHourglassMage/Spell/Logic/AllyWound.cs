namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.IO;

/// <summary>
/// 0.9.31 (Stefan): with friendly fire on, a Borrowed Time bolt that hurts a teammate sticks a cog in them like in an
/// enemy. Which hits on a player count, decided on that player's own game (player health is the owner's). Pure, tested.
/// </summary>
public static class AllyRules
{
    /// <summary>What a hit on a player means for the ally cogs.</summary>
    public enum HitKind
    {
        /// <summary>Nothing: not a teammate's spell, the player's own, the cog's own hit, or no health lost.</summary>
        None,

        /// <summary>A Horatio's Borrowed Time bolt: sticks a cog (or grows the one there) and records a tick.</summary>
        Bolt,

        /// <summary>Another teammate's spell on a player with a cog: records a tick (as on enemies).</summary>
        Record,
    }

    /// <param name="fromPlayer">The damage came from a player's spell (a PlayerDamageInfo).</param>
    /// <param name="source">That player's client id.</param>
    /// <param name="target">The client id of the player who lost the health.</param>
    /// <param name="isHostSpell">The spell was the one Borrowed Time is built on.</param>
    /// <param name="sourceIsHoratio">The source player plays the Hourglass Mage.</param>
    /// <param name="cogsOwnHit">The hit carries the cog's tag (its own small hits and pop): never counted again.</param>
    /// <param name="lost">Health actually lost (0 when friendly fire is off, dodged, or it healed instead).</param>
    public static HitKind Classify(bool fromPlayer, ulong source, ulong target, bool isHostSpell, bool sourceIsHoratio, bool cogsOwnHit, float lost)
    {
        if (!fromPlayer || source == target || cogsOwnHit || !(lost > 0f) || float.IsInfinity(lost)) return HitKind.None;
        return isHostSpell && sourceIsHoratio ? HitKind.Bolt : HitKind.Record;
    }
}

/// <summary>
/// 0.9.31: the ally-cog messages. Hit (a player's game to the host): who was hit, by whom, how much, the bolt's element,
/// a bolt or a record. Strike (the host to the hit player's game): the cog's small hit or pop on that player, for that
/// game to deal through its own hitbox (friendly-fire rules, armour, dodge). Protocol byte first; null for anything else.
/// </summary>
public static class AllyCodec
{
    public const byte Protocol = 1;

    public static byte[] EncodeHit(ulong target, ulong source, float lost, ushort element, bool bolt)
    {
        using var ms = new MemoryStream(24);
        using var w = new BinaryWriter(ms);
        w.Write(Protocol);
        w.Write(target); w.Write(source); w.Write(lost); w.Write(element); w.Write((byte)(bolt ? 1 : 0));
        w.Flush();
        return ms.ToArray();
    }

    public static (ulong Target, ulong Source, float Lost, ushort Element, bool Bolt)? DecodeHit(byte[]? data)
    {
        if (data == null || data.Length != 1 + 8 + 8 + 4 + 2 + 1 || data[0] != Protocol) return null;
        float lost = BitConverter.ToSingle(data, 17);
        if (!(lost > 0f) || float.IsInfinity(lost)) return null;
        return (BitConverter.ToUInt64(data, 1), BitConverter.ToUInt64(data, 9), lost, BitConverter.ToUInt16(data, 21), data[23] != 0);
    }

    /// <param name="pop">The pop (else a small hit).</param>
    /// <param name="critBonus">Added to the owner's crit chance (the cog's size).</param>
    public static byte[] EncodeStrike(ulong target, ulong owner, float damage, ushort element, bool pop, float critBonus)
    {
        using var ms = new MemoryStream(28);
        using var w = new BinaryWriter(ms);
        w.Write(Protocol);
        w.Write(target); w.Write(owner); w.Write(damage); w.Write(element); w.Write((byte)(pop ? 1 : 0)); w.Write(critBonus);
        w.Flush();
        return ms.ToArray();
    }

    public static (ulong Target, ulong Owner, float Damage, ushort Element, bool Pop, float CritBonus)? DecodeStrike(byte[]? data)
    {
        if (data == null || data.Length != 1 + 8 + 8 + 4 + 2 + 1 + 4 || data[0] != Protocol) return null;
        float dmg = BitConverter.ToSingle(data, 17);
        float crit = BitConverter.ToSingle(data, 24);
        if (!(dmg > 0f) || float.IsInfinity(dmg) || float.IsNaN(crit)) return null;
        return (BitConverter.ToUInt64(data, 1), BitConverter.ToUInt64(data, 9), dmg, BitConverter.ToUInt16(data, 21), data[23] != 0, crit);
    }
}
