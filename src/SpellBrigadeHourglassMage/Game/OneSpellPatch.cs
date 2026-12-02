namespace SpellBrigadeHourglassMage.Game;

using HarmonyLib;

/// <summary>
/// 0.9.23 balance matrix self-test only (patched only when Debug.SelfTestMatrix is armed; Stefan: the runs picked up
/// other weapons): the run keeps its starting spell only. The first spell equipped in the run is allowed, any other
/// spell card is refused, so the measured attack has no other weapons killing its targets or taking its level-ups.
/// </summary>
[HarmonyPatch]
internal static class OneSpellPatch
{
    private static SpellType? _first;
    private static int _refused;

    [HarmonyPatch(typeof(SpellEquipper), nameof(SpellEquipper.EquipSpell), new[] { typeof(SpellType) })]
    [HarmonyPrefix]
    private static bool ByType(SpellType spell) => Allow(spell);

    // a spell card from a store or level-up: the starting spell comes by type (EquipInitialSpell), so once that is in,
    // every spell card is refused
    [HarmonyPatch(typeof(SpellEquipper), nameof(SpellEquipper.EquipSpell), new[] { typeof(SpellItem) })]
    [HarmonyPrefix]
    private static bool ByItem()
    {
        if (_first == null) return true;
        if (_refused++ < 5) ModLog.Info("Visual self-test: one spell only: a spell card refused.");
        return false;
    }


    private static bool Allow(SpellType spell)
    {
        if (_first == null)
        {
            _first = spell;
            ModLog.Info($"Visual self-test: one spell only: {spell} is this run's spell; other spell cards are refused.");
            return true;
        }

        if (spell == _first.Value) return true;
        if (_refused++ < 5) ModLog.Info($"Visual self-test: one spell only: {spell} refused.");
        return false;
    }
}
