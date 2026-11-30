namespace SpellBrigadeHourglassMage.Core;

using System.Collections.Generic;
using System.Text.Json;

/// <summary>One of Horatio's skins: its ids and the files its own-rig model is built from.</summary>
public sealed class SkinInfo
{
    public int SkinId { get; init; }

    /// <summary>Short name used in GameObject names and the config.</summary>
    public string Key { get; init; } = "";

    /// <summary>Index in the character's skin list (the localisation keys use it).</summary>
    public int Index { get; init; }

    public string PrefabName { get; init; } = "";
    public string MeshFile { get; init; } = "";
    public string AnimFile { get; init; } = "";
    public string TextureFile { get; init; } = "";

    /// <summary>Clock hands (Pocket Watch): mesh with groups HandHour/HandMinute, its texture and its layout json.</summary>
    public string? HandsMesh { get; init; }
    public string? HandsTexture { get; init; }
    public string? HandsLayout { get; init; }

    public string Name { get; init; } = "";
    public string Description { get; init; } = "";

    public string NameKey => $"Skin_HourglassMage_{Index}";
    public string DescriptionKey => $"Skin_Description_HourglassMage_{Index}";

    /// <summary>NetworkObject.GlobalObjectIdHash seed of this skin's gameplay prefab (skin 0 keeps its 0.1.0 seed).</summary>
    public string HashSeed => Ids.HashSeedFor(PrefabName);
}

/// <summary>Horatio's skins. Every co-op peer needs the same list (same mod version, same PocketWatchSkin setting).</summary>
public static class Skins
{
    public static readonly SkinInfo Sandglass = new()
    {
        SkinId = Ids.SkinId, Key = "Sandglass", Index = 0, PrefabName = Ids.PrefabName,
        MeshFile = "HourglassMage_own.hgm", AnimFile = "HourglassMage.hga", TextureFile = "HourglassMage.png",
        Name = Texts.SkinName, Description = Texts.SkinDescription,
    };

    public static readonly SkinInfo PocketWatch = new()
    {
        SkinId = Ids.PocketWatchSkinId, Key = "PocketWatch", Index = 1, PrefabName = "GameplayPlayer_HourglassMage_Skin1",
        MeshFile = "HourglassMage_PocketWatch.hgm", AnimFile = "HourglassMage_PocketWatch.hga", TextureFile = "HourglassMage_PocketWatch.png",
        HandsMesh = "PocketWatchHands.hgm", HandsTexture = "PocketWatchHands.png", HandsLayout = "PocketWatchHands.json",
        Name = "Pocket Watch", Description = "Always exactly on time. Rarely early.",
    };

    public static readonly IReadOnlyList<SkinInfo> All = new[] { Sandglass, PocketWatch };

    public static SkinInfo? ById(int skinId)
    {
        foreach (var s in All)
            if (s.SkinId == skinId)
                return s;
        return null;
    }

    public static bool IsOurs(int skinId) => ById(skinId) != null;

    /// <summary>The skin to restore from the mod's save: the saved one if it exists and is switched on, else skin 0.</summary>
    public static int Restore(int saved, bool pocketWatchEnabled) =>
        saved == Ids.PocketWatchSkinId && !pocketWatchEnabled ? Ids.SkinId : IsOurs(saved) ? saved : Ids.SkinId;
}

/// <summary>Where the clock hands turn: pivot and face normal in the skin mesh's (Unity) model space.</summary>
public sealed class ClockHandsLayout
{
    public float[] Pivot { get; set; } = new float[3];
    public float[] Normal { get; set; } = { 0f, 0f, 1f };
    public float[] Up { get; set; } = { 0f, 1f, 0f };
    public float FaceRadius { get; set; }

    public static ClockHandsLayout? Parse(string json)
    {
        try
        {
            var l = JsonSerializer.Deserialize<ClockHandsLayout>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return l != null && l.Pivot.Length == 3 && l.Normal.Length == 3 ? l : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
