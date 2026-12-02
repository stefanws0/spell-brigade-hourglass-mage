namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Reflection;
using HarmonyLib;
using SpellBrigadeHourglassMage.Core;
using UnityEngine;

/// <summary>
/// 0.9.29: Last Grain's cheat-death save (<see cref="CheatDeath"/>). A prefix on the owner-authoritative
/// PlayerHealthContainer.RemoveHealthOnOwner(float amount, DamageInfo damageSource): only for the LOCAL player's own
/// health while he plays the Hourglass Mage, so it works the same for the host and co-op clients. A lethal hit is
/// clamped to leave 1 health; hits during the immunity after it are dropped. The one-hit curse is left alone.
/// </summary>
internal static class CheatDeathHook
{
    private const string Label = "PlayerHealthContainer.RemoveHealthOnOwner(float, DamageInfo)";
    public static readonly CheatDeath Save = new();
    public static bool Installed { get; private set; }

    /// <summary>The local Hourglass Mage's health container (set every frame by LastGrainSystem), else Zero.</summary>
    public static IntPtr LocalHealth;

    public static int Blocked { get; private set; }

    public static void Install(Harmony harmony)
    {
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var m = typeof(PlayerHealthContainer).GetMethod(nameof(PlayerHealthContainer.RemoveHealthOnOwner), flags, null,
                new[] { typeof(float), typeof(DamageInfo) }, null);
            if (m == null || !Spell.NativeCode.CanPatch(m, Label, out var why))
            {
                ModLog.Warn($"Last Grain: not patching {Label}; no cheat-death save.");
                return;
            }

            harmony.Patch(m, prefix: new HarmonyMethod(AccessTools.Method(typeof(CheatDeathHook), nameof(Prefix))));
            Installed = true;
            ModLog.Info($"Last Grain: cheat-death save hook on {Label} ({why}).");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Last Grain: could not patch {Label} ({ex.Message}); no cheat-death save.");
        }
    }

    public static void Configure()
    {
        Save.Enabled = ModConfig.CheatDeath.Value;
        Save.Cooldown = ModConfig.CheatDeathCooldown.Value;
        Save.Immunity = ModConfig.CheatDeathImmunity.Value;
    }

    // Harmony binds by name: RemoveHealthOnOwner(float amount, DamageInfo damageSource)
    private static bool Prefix(PlayerHealthContainer __instance, ref float amount, DamageInfo damageSource)
    {
        try
        {
            if (__instance == null || LocalHealth == IntPtr.Zero || __instance.Pointer != LocalHealth || !Save.Enabled) return true;
            bool curse = false;
            try
            {
                curse = damageSource != null && __instance.ShouldGetOneShotFromDamage(damageSource);
            }
            catch
            {
                curse = false;
            }

            float now = Time.time;
            float before = amount;
            var r = Save.OnDamage(ref amount, __instance.CurrentHealth, now, curse);
            if (r == SaveResult.Block)
            {
                Blocked++;
                return false;
            }

            if (r == SaveResult.Saved)
            {
                ModLog.Info(FormattableString.Invariant(
                    $"Last Grain: cheat-death save: a {before:0} hit on {__instance.CurrentHealth:0} health leaves 1; immune {Save.Immunity:0.0} s, next save in {Save.Cooldown:0} s."));
                try
                {
                    if (Save.Immunity > 0f) __instance.SetInvulnerable(Save.Immunity);
                }
                catch (Exception ex)
                {
                    ModLog.WarnOnce("cheatdeath-invuln", $"Last Grain: the game's invulnerability is unavailable ({ex.Message}); the save's own block still holds.");
                }

                LastGrainSystem.SaveRequest = true;
            }
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("cheatdeath", ex, Time.realtimeSinceStartup, 30f);
        }

        return true;
    }
}
