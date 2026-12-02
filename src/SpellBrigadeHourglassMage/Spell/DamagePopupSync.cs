namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Reflection;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// 0.9.31 (Stefan's co-op: the joining player missed damage numbers): the game has no damage-number broadcast. Each
/// machine shows the numbers of the hits it simulates itself (EnemyHealthContainer.ShowDamagePopup, called from its own
/// TakeDamage). The cogs' hits (small hits, pops, Chain arrivals, Explosion bursts, Lightning ricochets, element procs)
/// are dealt by the host alone, so only the host saw their numbers. The host now catches each number it shows for such
/// a hit (a prefix on ShowDamagePopup, nothing changed) and sends it with the cog sync; the client shows it through the
/// same game method on its copy of the enemy, so it looks the same (crit, popup type, element).
/// </summary>
internal static class DamagePopupSync
{
    private const string Label = "EnemyHealthContainer.ShowDamagePopup(HealthRemovalData, DamageInfo)";
    private static bool _showing;
    private static int _sent, _shown, _critSounds;
    private static float _lastCrit = -10f;

    public static void Install(Harmony harmony)
    {
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var m = typeof(EnemyHealthContainer).GetMethod(nameof(EnemyHealthContainer.ShowDamagePopup), flags, null,
                new[] { typeof(HealthRemovalData), typeof(DamageInfo) }, null);
            if (m == null || !NativeCode.CanPatch(m, Label, out var why))
            {
                ModLog.Warn($"Borrowed Time: not patching {Label}; clients won't see the cogs' damage numbers.");
                return;
            }

            harmony.Patch(m, prefix: new HarmonyMethod(AccessTools.Method(typeof(DamagePopupSync), nameof(Prefix))));
            ModLog.Info($"Borrowed Time: damage numbers for clients via {Label} ({why}).");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {Label} ({ex.Message}); clients won't see the cogs' damage numbers.");
        }
    }

    // Harmony binds by name: ShowDamagePopup(HealthRemovalData healthRemovalData, DamageInfo damageInfo)
    private static void Prefix(EnemyHealthContainer __instance, HealthRemovalData healthRemovalData, DamageInfo damageInfo)
    {
        if (_showing || !WoundSystem.IsHost || !CogSync.HasClients || __instance == null || healthRemovalData == null) return;
        try
        {
            var mode = SpellConfig.ClientDamageNumbersSetting?.Value ?? ClientDamageNumbers.Mod;
            if (mode == ClientDamageNumbers.Off) return;
            var spell = damageInfo?.TryCast<PlayerSpellDamageInfo>();
            var player = damageInfo?.TryCast<PlayerDamageInfo>();
            bool hostOnly = WoundSystem.Paying || DotGuard.Active || WoundSystem.IsWoundHit(spell);
            bool bolt = spell != null && spell.Spell == Horatios.Host && Horatios.IsHoratio(spell.OwnerClientId);
            if (!PopupRules.Send(mode, hostOnly, bolt)) return;
            var enemy = WoundSystem.EnemyOf(__instance);
            if (enemy == null) return;
            CogSync.HostDamage(CogSync.NetId(enemy), player != null ? player.OwnerClientId : NetworkManager.ServerClientId, healthRemovalData.DisplayDamage,
                healthRemovalData.EffectiveDamage, damageInfo != null ? damageInfo.Element : ElementType.None, healthRemovalData.IsCritical,
                (byte)(int)healthRemovalData.DamagePopupType, hostOnly);
            if (_sent++ == 0) ModLog.Info("Borrowed Time: first damage number sent to clients.");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-popup-send", ex, Time.realtimeSinceStartup, 30f);
        }
    }

    /// <summary>The client: the host's number on this game's copy of the enemy (<paramref name="enemy"/>, found by its network id).</summary>
    public static void Show(CogEvent e, Transform? enemy)
    {
        if (enemy == null || e.Radius <= 0f) return;
        try
        {
            var hc = enemy.GetComponent<EnemyHealthContainer>() ?? enemy.GetComponentInChildren<EnemyHealthContainer>();
            if (hc == null) return;
            var data = new HealthRemovalData
            {
                DisplayDamage = e.Radius, EffectiveDamage = e.X, DamageBeforeOverride = e.X, IsCritical = (e.Flags & 1) != 0,
                DamagePopupType = (DamagePopupType)e.Fill,
            };
            var info = new PlayerSpellDamageInfo(e.Owner, Horatios.Host) { Damage = e.X, Element = (ElementType)e.Element };
            info.SpellId = WoundSystem.WoundTag; // ours: never counted by the mod's hooks
            _showing = true;
            try
            {
                hc.ShowDamagePopup(data, info);
            }
            finally
            {
                _showing = false;
            }

            if (_shown++ == 0) ModLog.Info("Borrowed Time: first damage number from the host shown.");

            // 0.9.32 (Stefan, client: "sounded like it missed some sounds"): the game plays its crit sound inside its
            // own damage path (HealthContainer.RemoveHealth -> soundPlayer.criticalHitSound), so a crit of the cogs' own
            // hits (dealt on the host alone) only sounded on the host. The client plays the same game sound for them.
            if ((e.Flags & 3) == 3 && SpellConfig.Sounds.Value && SoundGate.Allow(ref _lastCrit, Time.time, 0.05f))
            {
                var sp = hc.soundPlayer;
                if (sp != null)
                {
                    sp.PlayCriticalHitSound();
                    if (_critSounds++ == 0) ModLog.Info("Borrowed Time: first crit sound for a host-only hit played.");
                }
            }
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-popup-show", ex, Time.realtimeSinceStartup, 30f);
        }
    }
}
