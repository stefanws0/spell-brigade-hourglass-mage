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

    /// <summary>
    /// 0.8.15: the skin's own portraits (outfit button, select screen, in-run player list); the Sandglass keeps
    /// Horatio's painted ones, the others have Portrait_&lt;Key&gt;.png and friends (0.8.17: painted in the vanilla thumbnail style, tools/make_skin_thumbnails.py).
    /// </summary>
    public string PortraitFile => Index == 0 ? "Portrait.png" : $"Portrait_{Key}.png";
    public string PortraitLockedFile => Index == 0 ? "PortraitLocked.png" : $"PortraitLocked_{Key}.png";
    public string PortraitGameplayFile => Index == 0 ? "PortraitGameplay.png" : $"PortraitGameplay_{Key}.png";

    /// <summary>Clock hands (Pocket Watch): mesh with groups HandHour/HandMinute, its texture and its layout json.</summary>
    public string? HandsMesh { get; init; }
    public string? HandsTexture { get; init; }
    public string? HandsLayout { get; init; }

    /// <summary>Candle flame (Candle Clock): layout json, the cards' frame sheet (0.8.18; was a white mask) and the
    /// halo's soft disc.</summary>
    public string? FlameLayout { get; init; }
    public string? FlameTexture { get; init; }
    public string? FlameGlowTexture { get; init; }

    /// <summary>Cuckoo bird: mesh (group "Bird"), palette texture and layout json.</summary>
    public string? BirdMesh { get; init; }
    public string? BirdTexture { get; init; }
    public string? BirdLayout { get; init; }

    /// <summary>
    /// 0.8.18: the model's scale against the body it replaces, in every scene (select screen, lobby, run). The Pocket
    /// Watch's wide coat and big watch covered a third more of the screen than Horatio at the same height (front
    /// silhouette 1.78 against 1.35 m^2 in MenuIdle; the Candle 1.22, the Cuckoo 1.37); 0.9 brings it to 1.44.
    /// </summary>
    public float ModelScale { get; init; } = 1f;

    public string Name { get; init; } = "";
    public string Description { get; init; } = "";

    public string NameKey => $"Skin_HourglassMage_{Index}";
    public string DescriptionKey => $"Skin_Description_HourglassMage_{Index}";

    /// <summary>NetworkObject.GlobalObjectIdHash seed of this skin's gameplay prefab (skin 0 keeps its 0.1.0 seed).</summary>
    public string HashSeed => Ids.HashSeedFor(PrefabName);
}

/// <summary>Horatio's skins. Every co-op peer needs the same list (same mod version, same Model.*Skin settings).</summary>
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
        ModelScale = 0.9f,
        Name = "Pocket Watch", Description = "Always exactly on time. Rarely early.",
    };

    public static readonly SkinInfo CandleClock = new()
    {
        SkinId = Ids.CandleSkinId, Key = "Candle", Index = 2, PrefabName = "GameplayPlayer_HourglassMage_Skin2",
        MeshFile = "HourglassMage_Candle.hgm", AnimFile = "HourglassMage_Candle.hga", TextureFile = "HourglassMage_Candle.png",
        FlameLayout = "CandleFlame.json", FlameTexture = "FlameSheet.png", FlameGlowTexture = "FlameGlow.png",
        Name = "Candle Clock", Description = "Burns one hour per ring. Mind the drips.",
    };

    public static readonly SkinInfo Cuckoo = new()
    {
        SkinId = Ids.CuckooSkinId, Key = "Cuckoo", Index = 3, PrefabName = "GameplayPlayer_HourglassMage_Skin3",
        MeshFile = "HourglassMage_Cuckoo.hgm", AnimFile = "HourglassMage_Cuckoo.hga", TextureFile = "HourglassMage_Cuckoo.png",
        HandsMesh = "CuckooHands.hgm", HandsTexture = "CuckooHands.png", HandsLayout = "CuckooHands.json",
        BirdMesh = "CuckooBird.hgm", BirdTexture = "CuckooBird.png", BirdLayout = "CuckooBird.json",
        Name = "Cuckoo Clock", Description = "Black Forest oak. Calls on the hour.",
    };

    public static readonly IReadOnlyList<SkinInfo> All = new[] { Sandglass, PocketWatch, CandleClock, Cuckoo };

    public static SkinInfo? ById(int skinId)
    {
        foreach (var s in All)
            if (s.SkinId == skinId)
                return s;
        return null;
    }

    public static bool IsOurs(int skinId) => ById(skinId) != null;

    /// <summary>The skin to restore from the mod's save: the saved one if it exists and is switched on, else skin 0.</summary>
    public static int Restore(int saved, System.Func<int, bool> enabled) =>
        saved != Ids.SkinId && IsOurs(saved) && enabled(saved) ? saved : Ids.SkinId;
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
