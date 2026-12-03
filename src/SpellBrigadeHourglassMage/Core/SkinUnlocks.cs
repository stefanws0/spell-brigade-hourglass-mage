namespace SpellBrigadeHourglassMage.Core;

/// <summary>
/// 0.8.20: when Horatio's skins unlock. The game locks its own skins by challenges; Horatio's follow his rank and
/// prestige (the numbers the game keeps for every wizard, the mod keeps them for Horatio in its own save):
/// the Pocket Watch at rank 3, the Candle Clock at rank 6 (the ranks that give a title), the Cuckoo Clock at prestige 1
/// (his prestige skin: it starts the run with the Fist instead of Borrowed Time). Once he has prestiged, the rank
/// skins stay open even though his rank starts again at 1.
/// </summary>
public static class SkinUnlocks
{
    public const int PocketWatchRank = 3;
    public const int CandleRank = 6;
    public const int CuckooPrestige = 1;

    /// <summary>The prestige skin's starting spell (SpellType.Fist, the potato wizard's "Clobbery").</summary>
    public const int PrestigeSpell = 26;

    /// <summary>Whether a skin of Horatio's is open at this rank and prestige (any other skin: true).</summary>
    public static bool IsUnlocked(int skinId, int rank, int prestige, bool unlockAll = false)
    {
        if (unlockAll) return true;
        return skinId switch
        {
            Ids.PocketWatchSkinId => prestige >= 1 || rank >= PocketWatchRank,
            Ids.CandleSkinId => prestige >= 1 || rank >= CandleRank,
            Ids.CuckooSkinId => prestige >= CuckooPrestige,
            _ => true,
        };
    }

    /// <summary>The line the outfit menu shows for a locked skin ("" for a skin that is never locked).</summary>
    public static string LockText(int skinId) => skinId switch
    {
        Ids.PocketWatchSkinId => $"Reach rank {PocketWatchRank} as {Texts.Name}",
        Ids.CandleSkinId => $"Reach rank {CandleRank} as {Texts.Name}",
        Ids.CuckooSkinId => $"Reach Prestige {CuckooPrestige} as {Texts.Name}",
        _ => "",
    };

    /// <summary>The localization key of a skin's lock line.</summary>
    public static string LockKey(int skinId) => $"Skin_Locked_HourglassMage_{Skins.ById(skinId)?.Index ?? 0}";

    /// <summary>The prestige skin (the game gives it the character's InitialPrestigeSpell).</summary>
    public static bool IsPrestigeSkin(int skinId) => skinId == Ids.CuckooSkinId;

    /// <summary>
    /// Whether a Horatio in this skin holds Borrowed Time. The prestige skin starts with the Fist instead: no Borrowed
    /// Time clocks, red cards, cog bolts or icons for him (an Orb bought in the store stays a plain Orb).
    /// </summary>
    public static bool HoldsBorrowedTime(int skinId) => !IsPrestigeSkin(skinId);

    /// <summary>
    /// The skin to wear: the stored one when it exists, is switched on and is unlocked, else the Sandglass.
    /// </summary>
    public static int Wearable(int stored, System.Func<int, bool> enabled, System.Func<int, bool> unlocked) =>
        Skins.IsOurs(stored) && enabled(stored) && unlocked(stored) ? stored : Ids.SkinId;

    /// <summary>
    /// 0.9.37: one line for the log: Horatio's rank and prestige and which of his skins are open and locked
    /// ("rank 3, prestige 0: open 1000, 1001; locked 1002, 1003").
    /// </summary>
    public static string Summary(int rank, int prestige, bool unlockAll)
    {
        var open = new System.Collections.Generic.List<int>();
        var locked = new System.Collections.Generic.List<int>();
        foreach (var s in Skins.All) (IsUnlocked(s.SkinId, rank, prestige, unlockAll) ? open : locked).Add(s.SkinId);
        return $"rank {rank}, prestige {prestige}{(unlockAll ? " (all unlocked for testing)" : "")}: open {string.Join(", ", open)}; " +
               $"locked {(locked.Count == 0 ? "none" : string.Join(", ", locked))}";
    }

    /// <summary>
    /// 0.9.37: whether the game may set this character's rank now. The game keeps an interrupted run's rank in a
    /// recovery note (RunProgressMemento, in PlayerPrefs) and writes it back at the next start (RunProgressOriginator.
    /// Restore). PlayerPrefs is one per PC, while the mod keeps Horatio's rank per r2modman profile, so a run broken
    /// off in one profile (or in a test tour that sets his rank) overwrote his rank in the next profile started: his
    /// rank 10 in "test" became the 1 of a skin tour's run. Horatio's rank comes from the mod's save only; the recovery
    /// keeps setting the game's own wizards.
    /// </summary>
    public static bool RankMaySet(int character, bool recoveringRun) => !(recoveringRun && character == Ids.CharacterId);
}
