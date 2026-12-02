namespace SpellBrigadeHourglassMage.Spell;

using System.Collections.Generic;
using System.Globalization;

/// <summary>Borrowed Time's player-facing text (English in every language for now).</summary>
public static class SpellTexts
{
    public const string Name = "Borrowed Time";
    public const string TitleKey = "HourglassMage_Spell_BorrowedTime";
    public const string DescriptionKey = "HourglassMage_Spell_BorrowedTime_Description";

    public static string Description(BorrowedTimeSettings s) => s.Mode == WoundMode.HitTicks
        ? string.Format(CultureInfo.InvariantCulture,
            "Throws a spinning cog that sticks in the enemy it hits. For {0:0.#} s every hit that enemy takes, from anyone, " +
            "winds it up (up to {1} hits); then it pops for that many times its own damage, in one hit. Another cog on it adds a second.",
            s.WoundDuration, s.MaxTicks)
        : string.Format(CultureInfo.InvariantCulture,
            "Throws a spinning cog that sticks in the enemy it hits. For {0:0.#} s it records {1:0}% of all damage that enemy " +
            "takes, from anyone, then pops: the whole recording as one hit. Another cog on it adds a second.",
            s.WoundDuration, s.WoundRecord * 100f);

    public static IReadOnlyList<(string Key, string Text)> Entries(BorrowedTimeSettings s)
    {
        var list = new List<(string, string)> { (TitleKey, Name), (DescriptionKey, Description(s)) };
        foreach (var v in WoundVariants.Ours)
        {
            list.Add(($"HourglassMage_BT_Variant{v}", WoundVariants.Name(v)));
            list.Add(($"HourglassMage_BT_Variant{v}_Description", WoundVariants.Description(v)));
        }

        return list;
    }
}
