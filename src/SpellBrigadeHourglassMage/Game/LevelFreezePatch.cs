namespace SpellBrigadeHourglassMage.Game;

using HarmonyLib;

/// <summary>
/// 0.9.23 balance matrix self-test only (patched only when Debug.SelfTestMatrix is armed): once the soak starts, the
/// party stops levelling (a 20-minute matrix run went from level 11 to 68 and every later element measured stronger),
/// so every element is measured at the same level and upgrades.
/// </summary>
// not LevelUp: skipping it made the game call it again in a loop (the XP stays over the bar), hanging the run
[HarmonyPatch(typeof(PartyLevelManager), nameof(PartyLevelManager.TryAddExperience))]
internal static class LevelFreezePatch
{
    public static bool Frozen;
    private static int _skipped;

    private static bool Prefix()
    {
        if (!Frozen) return true;
        if (_skipped == 0) ModLog.Info("Visual self-test: matrix: experience ignored from now on (levels frozen for the measurement).");
        _skipped = 1;
        return false;
    }
}
