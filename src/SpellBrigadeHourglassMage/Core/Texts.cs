namespace SpellBrigadeHourglassMage.Core;

using System.Collections.Generic;

/// <summary>Player-facing text, added to the game's "Localization_Strings" table (English in every language for now).</summary>
public static class Texts
{
    public const string Table = "Localization_Strings";
    public const string Name = "Hourglass Mage";
    public const string Alias = "Keeper of the Last Grain";

    public static string Description(LastGrainSettings s) =>
        $"Time bends around them. LAST GRAIN: when health drops below {Pct(s.HpThreshold)}, a violet bubble opens around " +
        $"the Hourglass Mage for {s.Duration:0.#} s. Enemies and their projectiles inside move at {Pct(s.SpeedMultiplier)} speed. " +
        $"Recharges in {s.Cooldown:0} s.";

    public const string SkinName = "Sandglass";
    public const string SkinDescription = "Every grain counts.";

    public static string CharacterKey(string suffix = "") => $"Character_{Ids.CharacterId}{suffix}";

    public const string SkinNameKey = "Skin_HourglassMage_0";
    public const string SkinDescriptionKey = "Skin_Description_HourglassMage_0";

    /// <summary>Every key the mod adds, with its text.</summary>
    public static IReadOnlyList<(string Key, string Text)> Entries(LastGrainSettings s) => new[]
    {
        (CharacterKey(), Name),
        (CharacterKey("_Alias"), Alias),
        (CharacterKey("_Description"), Description(s)),
        (SkinNameKey, SkinName),
        (SkinDescriptionKey, SkinDescription),
    };

    private static string Pct(float f) => $"{f * 100f:0} %";
}
