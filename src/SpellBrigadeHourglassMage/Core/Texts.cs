namespace SpellBrigadeHourglassMage.Core;

using System.Collections.Generic;

/// <summary>Player-facing text, added to the game's "Localization_Strings" table (English in every language for now).</summary>
public static class Texts
{
    public const string Table = "Localization_Strings";

    /// <summary>The character's display name. Change it here only: every text below uses it.</summary>
    public const string Name = "Horatio";

    public const string Alias = "Keeper of the Last Grain";
    public const string PerkName = "Last Grain";

    public static string Description(LastGrainSettings s) =>
        $"Time bends around {Name}. When a hit drops them below {Pct(s.HpThreshold)} health, the last grain falls: " +
        $"a bubble of slowed time holds every enemy near them.";

    /// <summary>The TRAITS row on the character-select screen.</summary>
    public static string Trait(LastGrainSettings s) =>
        $"<b>{PerkName}</b>: a hit that drops you below {Pct(s.HpThreshold)} health opens a {s.Radius.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} m bubble for " +
        $"{s.Duration:0.#} s. Enemies inside move, shoot and fire projectiles {Pct(s.SlowFactor)} slower. " +
        $"Recharges in {s.Cooldown:0} s.";

    public const string SkinName = "Sandglass";
    public const string SkinDescription = "Every grain counts.";

    public static string CharacterKey(string suffix = "") => $"Character_{Ids.CharacterId}{suffix}";

    public const string SkinNameKey = "Skin_HourglassMage_0";
    public const string SkinDescriptionKey = "Skin_Description_HourglassMage_0";
    public const string TraitKey = "HourglassMage_Trait_LastGrain";

    /// <summary>Every key the mod adds, with its text.</summary>
    public static IReadOnlyList<(string Key, string Text)> Entries(LastGrainSettings s) => new[]
    {
        (CharacterKey(), Name),
        (CharacterKey("_Alias"), Alias),
        (CharacterKey("_Description"), Description(s)),
        (SkinNameKey, SkinName),
        (SkinDescriptionKey, SkinDescription),
        (Skins.PocketWatch.NameKey, Skins.PocketWatch.Name),
        (Skins.PocketWatch.DescriptionKey, Skins.PocketWatch.Description),
        (Skins.CandleClock.NameKey, Skins.CandleClock.Name),
        (Skins.CandleClock.DescriptionKey, Skins.CandleClock.Description),
        (Skins.Cuckoo.NameKey, Skins.Cuckoo.Name),
        (Skins.Cuckoo.DescriptionKey, Skins.Cuckoo.Description),
        (TraitKey, Trait(s)),
        (SkinUnlocks.LockKey(Ids.PocketWatchSkinId), SkinUnlocks.LockText(Ids.PocketWatchSkinId)),
        (SkinUnlocks.LockKey(Ids.CandleSkinId), SkinUnlocks.LockText(Ids.CandleSkinId)),
        (SkinUnlocks.LockKey(Ids.CuckooSkinId), SkinUnlocks.LockText(Ids.CuckooSkinId)),
    };

    private static string Pct(float f) => $"{f * 100f:0}%";
}
