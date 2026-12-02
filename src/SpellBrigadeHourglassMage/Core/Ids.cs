namespace SpellBrigadeHourglassMage.Core;

using System.Collections.Generic;
using System.Text;

/// <summary>The mod's fixed identifiers. Every co-op peer must agree on all of them.</summary>
public static class Ids
{
    /// <summary>CharacterId value of the Hourglass Mage (the game's own ids are 0..16 and 99999).</summary>
    public const int CharacterId = 1000;

    /// <summary>SkinId of its first skin, the Sandglass (the game's own skins are 0..132).</summary>
    public const int SkinId = 1000;

    /// <summary>SkinId of the Pocket Watch skin (0.8.0).</summary>
    public const int PocketWatchSkinId = 1001;

    /// <summary>SkinIds of the Candle Clock and Cuckoo Clock skins (0.8.1).</summary>
    public const int CandleSkinId = 1002;
    public const int CuckooSkinId = 1003;

    /// <summary>The game character the Hourglass Mage is built from (IllusionMage = Eugenie).</summary>
    public const int DonorCharacterId = 15;

    /// <summary>IllusionMage_0.</summary>
    public const int DonorSkinId = 117;

    public const string PrefabName = "GameplayPlayer_HourglassMage_Skin0";
    public const string HashSeed = "com.stefanws0.spellbrigadehourglassmage/" + PrefabName;

    public static string HashSeedFor(string prefabName) => "com.stefanws0.spellbrigadehourglassmage/" + prefabName;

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
    public static uint PickFreeHash(ICollection<uint> taken) => PickFreeHash(taken, HashSeed);

    /// <summary>The same for any of the mod's prefabs: FNV-1a of <paramref name="seed"/>, re-salted until free.</summary>
    public static uint PickFreeHash(ICollection<uint> taken, string seed)
    {
        uint h = Fnv1a(seed);
        for (int salt = 1; h == 0 || taken.Contains(h); salt++) h = Fnv1a(seed + "#" + salt);
        return h;
    }
}
