namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

/// <summary>
/// 0.9.12: a guard on SpellVariantEntry.Show (the escape menu's spell details, one row per picked variant). For our red
/// upgrades (204-207) when the game's repository lookup finds nothing, the row is filled by us (our localisation keys,
/// "Nx") instead of letting Show throw. Also <see cref="Check"/> for the self-test: Show on a live entry for each of ours.
/// </summary>
internal static class VariantDetailsGuard
{
    public static void Install(Harmony harmony)
    {
        const string label = "SpellVariantEntry.Show";
        try
        {
            var m = typeof(SpellVariantEntry).GetMethod(nameof(SpellVariantEntry.Show), BindingFlags.Instance | BindingFlags.Public,
                null, new[] { typeof(SpellType), typeof(SpellVariant), typeof(int) }, null);
            if (m == null || !NativeCode.CanPatch(m, label, out var why))
            {
                ModLog.Info($"Borrowed Time: {label} not guarded; the repository registration alone covers the details panel.");
                return;
            }

            harmony.Patch(m, prefix: new HarmonyMethod(AccessTools.Method(typeof(VariantDetailsGuard), nameof(Prefix))));
            ModLog.Step($"Borrowed Time: {label} guarded for the red upgrades ({why})");
        }
        catch (Exception ex)
        {
            ModLog.Info($"Borrowed Time: couldn't guard SpellVariantEntry.Show ({ex.Message}).");
        }
    }

    private static bool Prefix(SpellVariantEntry __instance, SpellType spell, SpellVariant variant, int stacks)
    {
        try
        {
            int v = (int)variant;
            if (v < 204 || v > 207) return true;
            if (StoreItemDataRepository.Get(spell, variant) != null) return true; // the game can show it itself
            Fill(__instance, v, stacks);
            return false;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-variant-details", ex, Time.unscaledTime, 30f);
            return false; // never let the menu throw over our row
        }
    }

    private static void Fill(SpellVariantEntry e, int v, int stacks)
    {
        if (e.variantShortDescription != null)
            e.variantShortDescription.SetEntry(WoundUpgrades.DescKey(v));
        if (e.variantStacks != null) e.variantStacks.SetText($"{stacks}x");
    }

    /// <summary>Self-test: Show on a (possibly inactive) details row for each red upgrade; logs ok or the exception.</summary>
    public static void Check()
    {
        SpellVariantEntry? entry = null;
        foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<SpellVariantEntry>()))
        {
            entry = o.TryCast<SpellVariantEntry>();
            if (entry != null) break;
        }

        if (entry == null)
        {
            ModLog.Info("Visual self-test: spell details check skipped (no details row loaded yet).");
            return;
        }

        foreach (var v in WoundVariants.Ours)
        {
            try
            {
                entry.Show(Horatios.Host, (SpellVariant)v, 2);
                bool repo = StoreItemDataRepository.Get(Horatios.Host, (SpellVariant)v) != null;
                ModLog.Info($"Visual self-test: spell details row for {WoundVariants.Name(v)} ({v}): ok ({(repo ? "the game's own lookup" : "our guard")}).");
            }
            catch (Exception ex)
            {
                ModLog.Info($"Visual self-test: spell details row for {WoundVariants.Name(v)} ({v}): FAILED: {ex.GetType().Name}: {ex.Message}");
            }
        }
    }
}
