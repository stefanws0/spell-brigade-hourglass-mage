namespace SpellBrigadeHourglassMage.Core;

using System.Collections.Generic;
using System.Text;

/// <summary>The mod's fixed identifiers. Every co-op peer must agree on all of them.</summary>
public static class Ids
{
    /// <summary>CharacterId value of the Hourglass Mage (the game's own ids are 0..16 and 99999).</summary>
    public const int CharacterId = 1000;

    /// <summary>SkinId of its only skin (the game's own skins are 0..132).</summary>
    public const int SkinId = 1000;

    /// <summary>The game character the Hourglass Mage is built from (IllusionMage = Eugenie).</summary>
    public const int DonorCharacterId = 15;

    /// <summary>IllusionMage_0.</summary>
    public const int DonorSkinId = 117;

    public const string PrefabName = "GameplayPlayer_HourglassMage_Skin0";
    public const string HashSeed = "com.stefanws0.spellbrigadehourglassmage/" + PrefabName;

    /// <summary>NetworkObject.GlobalObjectIdHash of the gameplay prefab: FNV-1a of <see cref="HashSeed"/>.</summary>
    public static uint PrefabHash => Fnv1a(HashSeed);

    public static uint Fnv1a(string s)
    {
        uint h = 2166136261;
        foreach (var b in Encoding.UTF8.GetBytes(s))
        {
            h ^= b;
            h *= 16777619;
        }

        return h;
    }

    /// <summary>
    /// The prefab hash, re-salted until it differs from every hash in use. The game's prefab lists are the same on
    /// every peer that has the same game version, so every peer picks the same value.
    /// </summary>
    public static uint PickFreeHash(ICollection<uint> taken)
    {
        uint h = PrefabHash;
        for (int salt = 1; h == 0 || taken.Contains(h); salt++) h = Fnv1a(HashSeed + "#" + salt);
        return h;
    }
}
