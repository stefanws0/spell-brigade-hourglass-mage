namespace SpellBrigadeHourglassMage.Spell;

using System.Collections.Generic;
using System.Globalization;

/// <summary>Borrowed Time's player-facing text (English in every language for now).</summary>
public static class SpellTexts
{
    public const string Name = "Borrowed Time";
    public const string TitleKey = "HourglassMage_Spell_BorrowedTime";
    public const string DescriptionKey = "HourglassMage_Spell_BorrowedTime_Description";

    public static string Description(BorrowedTimeSettings s) => string.Format(CultureInfo.InvariantCulture,
        "Fires sand bolts that pin a clock on enemies. For {0:0.#} s the clock banks {1:0}% of all damage the enemy takes, " +
        "from anyone, then bursts at 12: the whole bank to that enemy and {2:0}% of it to enemies within {3:0.#} m.",
        s.ClockDuration, s.BankShare * 100f, s.SplashShare * 100f, s.SplashRadius);

    public static IReadOnlyList<(string Key, string Text)> Entries(BorrowedTimeSettings s) => new[]
    {
        (TitleKey, Name),
        (DescriptionKey, Description(s)),
        ("HourglassMage_BT_Variant201", RedVariantMath.Name(RedVariantMath.Inheritance)),
        ("HourglassMage_BT_Variant201_Description", RedVariantMath.Description(RedVariantMath.Inheritance)),
        ("HourglassMage_BT_Variant202", RedVariantMath.Name(RedVariantMath.ChainReaction)),
        ("HourglassMage_BT_Variant202_Description", RedVariantMath.Description(RedVariantMath.ChainReaction)),
        ("HourglassMage_BT_Variant203", RedVariantMath.Name(RedVariantMath.Insurance)),
        ("HourglassMage_BT_Variant203_Description", RedVariantMath.Description(RedVariantMath.Insurance)),
    };
}
