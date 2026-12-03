namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using HarmonyLib;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;

/// <summary>
/// 0.9.23 (Stefan: the end-of-run stats showed Borrowed Time as "Astral Orbs" with the Orb's picture): the end screen
/// draws each player's spells through SpellEntry.Show(CachedSpellStat), which reads the spell's configuration name and
/// its SpellIconContainer icon. By then the run is over, there is no live Horatio, so the in-run name and icon swaps
/// (SpellUi, SpellIconHook) are off. Here, while a Horatio's row is being drawn (CharacterEntry.Show for a player
/// whose character is Horatio, or SpellEntryGroup.Show after a run played as Horatio), the host spell's entry gets
/// Borrowed Time's name and icon. Other players' Orbs stay Astral Orbs.
/// </summary>
internal static class EndScreenHook
{
    /// <summary>While above 0, the host spell's icon is Borrowed Time's even without a live Horatio (read by SpellIconHook).</summary>
    public static int Drawing;

    private static int _logged;

    public static void Install(Harmony harmony)
    {
        var hooked = new List<string>();
        try
        {
            if (Patch(harmony, AccessTools.Method(typeof(CharacterEntry), nameof(CharacterEntry.Show), new[] { typeof(PlayerData) }), "CharacterEntry.Show(PlayerData)", nameof(CharacterPrefix), nameof(Done)))
                hooked.Add("CharacterEntry.Show");
            if (Patch(harmony, AccessTools.Method(typeof(SpellEntryGroup), nameof(SpellEntryGroup.Show)), "SpellEntryGroup.Show", nameof(GroupPrefix), nameof(Done)))
                hooked.Add("SpellEntryGroup.Show");
            if (Patch(harmony, AccessTools.Method(typeof(SpellEntry), nameof(SpellEntry.Show), new[] { typeof(CachedSpellStat) }), "SpellEntry.Show(CachedSpellStat)", null, nameof(EntryPostfix)))
                hooked.Add("SpellEntry.Show");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: end-screen hooks failed: {ex.Message}");
        }

        ModLog.Info($"Borrowed Time: end-screen hooks: {(hooked.Count == 0 ? "none (the end screen shows the host spell)" : string.Join(", ", hooked))}.");
    }

    private static bool Patch(Harmony harmony, System.Reflection.MethodBase? method, string label, string? prefix, string? postfix)
    {
        if (method == null || !NativeCode.CanPatch(method, label, out _)) return false;
        harmony.Patch(method,
            prefix: prefix == null ? null : new HarmonyMethod(AccessTools.Method(typeof(EndScreenHook), prefix)),
            postfix: postfix == null ? null : new HarmonyMethod(AccessTools.Method(typeof(EndScreenHook), postfix)));
        return true;
    }

    private static void CharacterPrefix(PlayerData playerData, out bool __state)
    {
        __state = false;
        try
        {
            var id = playerData?.PlayerIdentification;
            if (id == null) return;
            ulong local = Unity.Netcode.NetworkManager.Singleton != null ? Unity.Netcode.NetworkManager.Singleton.LocalClientId : 0UL;
            __state = EndScreen.IsHoratioRow((int)id.CharacterId, (int)CharacterSetup.Id, id.ClientId, local, Horatios.LastRunHoratio, (int)id.SkinId);
            if (__state) Drawing++;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-end-char", ex, Time.realtimeSinceStartup, 30f);
        }
    }

    private static void GroupPrefix(out bool __state)
    {
        __state = Horatios.LastRunHoratio;
        if (__state) Drawing++;
    }

    private static void Done(bool __state)
    {
        if (__state && Drawing > 0) Drawing--;
    }

    private static void EntryPostfix(SpellEntry __instance, CachedSpellStat stats)
    {
        if (Drawing <= 0 || __instance == null || stats == null || stats.Spell != Horatios.Host) return;
        try
        {
            string? orb = SpellUi.HostTitleNow();
            int renamed = 0;
            foreach (var t in __instance.GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (t != null && EndScreen.ShouldRename(t.text, orb, SpellTexts.Name))
                {
                    t.text = SpellTexts.Name;
                    renamed++;
                }

            // the icon: SpellEntry.Show set it through SpellIconContainer.GetIcon while Drawing was on, so it is ours
            if (_logged++ < 3) ModLog.Info($"Borrowed Time: end screen: {stats.Spell} shown as {SpellTexts.Name} ({renamed} text(s), icon swapped).");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-end-entry", ex, Time.realtimeSinceStartup, 30f);
        }
    }
}
