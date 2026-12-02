namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;

/// <summary>
/// Borrowed Time's icons in a run (HUD spell slot, store and upgrade cards, stat panels), per player. Borrowed Time IS
/// the host spell (the Orb) for Horatio, and every one of those UI spots asks the Orb's shared
/// <c>SpellConfiguration.IconContainer</c> for its sprite through <c>SpellIconContainer.GetIcon(ElementType)</c>
/// (SbProbe xref: SpellSlot.SetFrame, SpellCard.Setup/SetFrame, SpellImprovementCard, SpellVariantCard,
/// SpellInfusionCard, StatPanel_Spells.ShowEntry, SpellEntry/SpellStatButton.Show, GameplaySpellOverviewUI.Show, ...).
/// So the lookup itself is patched, never the shared configuration: a postfix on GetIcon answers with Borrowed Time's
/// icon for the same element (<see cref="SpellIcons"/>; combination slots show their first element's) when the
/// container is the Orb's and the local player is Horatio. GameplaySpellOverviewUI.Show is the one view that shows
/// ANOTHER player's spells; while it draws someone who isn't the local Horatio, the swap is off, so a co-op
/// partner's real Orb keeps its own icon.
/// </summary>
internal static class SpellIconHook
{
    private static IntPtr _orbIcons;
    private static int _otherPlayer;
    private static bool _loggedSwap;

    public static void Install(Harmony harmony)
    {
        var hooked = new List<string>();
        try
        {
            var getIcon = AccessTools.Method(typeof(SpellIconContainer), nameof(SpellIconContainer.GetIcon), new[] { typeof(ElementType) });
            if (Patch(harmony, getIcon, "SpellIconContainer.GetIcon(ElementType)", null, nameof(GetIconPostfix)))
                hooked.Add("SpellIconContainer.GetIcon(ElementType) [postfix]");
            else
            {
                ModLog.Warn("Borrowed Time: HUD and store keep the host spell's icons (GetIcon not patched).");
                return;
            }

            var show = AccessTools.Method(typeof(GameplaySpellOverviewUI), nameof(GameplaySpellOverviewUI.Show),
                new[] { typeof(GameplayPlayerIdentity), typeof(SpellType), typeof(SpellConfiguration) });
            if (Patch(harmony, show, "GameplaySpellOverviewUI.Show(player, spell, configuration)", nameof(OverviewPrefix), nameof(OverviewPostfix)))
                hooked.Add("GameplaySpellOverviewUI.Show [prefix+postfix: other players keep their Orb icon]");
            else
                ModLog.Warn("Borrowed Time: GameplaySpellOverviewUI.Show not patched; another player's Orb may show Borrowed Time's icon there.");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: icon hooks failed: {ex.Message}");
        }

        ModLog.Info($"Borrowed Time: in-run icon hooks attached: {(hooked.Count == 0 ? "none" : string.Join("; ", hooked))}.");
    }

    private static bool Patch(Harmony harmony, MethodBase? method, string label, string? prefix, string? postfix)
    {
        if (method == null || !NativeCode.CanPatch(method, label, out var why))
        {
            ModLog.Warn($"Borrowed Time: not patching {label}.");
            return false;
        }

        harmony.Patch(method,
            prefix: prefix == null ? null : new HarmonyMethod(AccessTools.Method(typeof(SpellIconHook), prefix)),
            postfix: postfix == null ? null : new HarmonyMethod(AccessTools.Method(typeof(SpellIconHook), postfix)));
        ModLog.Step($"Borrowed Time: patched {label} ({why})");
        return true;
    }

    private static void GetIconPostfix(SpellIconContainer __instance, ElementType element, ref Sprite __result)
    {
        try
        {
            // 0.9.23: also while the end screen draws a Horatio's spells (EndScreenHook), when no live Horatio is left
            bool on = EndScreenHook.Drawing > 0 || _otherPlayer == 0 && Horatios.LocalHoratio != null;
            if (!on || __instance == null || !Horatios.Active) return;
            if (!IsHostIcons(__instance)) return;
            var mine = SpellIcons.Container(__instance);
            if (mine == null || mine.Pointer == __instance.Pointer) return;
            var s = mine.GetIcon(element); // our container isn't the Orb's, so this postfix leaves it alone
            if (s == null) return;
            __result = s;
            if (!_loggedSwap)
            {
                _loggedSwap = true;
                ModLog.Info($"Borrowed Time: showing its own icon for {Horatios.Host} ({element}) in the run UI.");
            }
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-icon", ex, Time.realtimeSinceStartup, 30f);
        }
    }

    /// <summary>Once a frame: no overview can still be drawing, so a count left by an exception mid-Show is cleared.</summary>
    public static void EndFrame() => _otherPlayer = 0;

    private static void OverviewPrefix(GameplayPlayerIdentity player, out bool __state)
    {
        var local = Horatios.LocalHoratio;
        __state = player != null && (local == null || player.Pointer != local.Pointer);
        if (__state) _otherPlayer++;
    }

    private static void OverviewPostfix(bool __state)
    {
        if (__state && _otherPlayer > 0) _otherPlayer--;
    }

    /// <summary>True for the host spell's own icon container (its SpellData's configuration, looked up once).</summary>
    private static bool IsHostIcons(SpellIconContainer c)
    {
        if (_orbIcons == IntPtr.Zero)
        {
            var cfg = CharacterInfoDisplay.GetSpellData(Horatios.Host)?.Configuration;
            var icons = cfg?.IconContainer;
            if (icons == null) return false;
            _orbIcons = icons.Pointer;
        }

        return c.Pointer == _orbIcons;
    }
}
