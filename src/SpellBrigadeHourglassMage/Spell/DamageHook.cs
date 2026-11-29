namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

/// <summary>
/// One prefix + postfix on <c>EnemyHealthContainer.RemoveHealthOnOwner(float amount, DamageInfo damageSource)</c>: the
/// owner-side (host-side, for enemies) end of every kind of enemy damage. Spell hits, burn and acid ticks, ricochets
/// and explosions all end here, from any player, so it sees "ALL damage the enemy takes". The postfix measures the
/// health actually lost (resistances and overkill already applied), banks it into the enemy's clocks, and pins a new
/// clock when the hit came from a Horatio's Borrowed Time bolt. The mod's own burst damage never banks or pins.
/// Installed behind <see cref="NativeCode.CanPatch"/>; on refusal Borrowed Time still casts, but no clocks appear.
/// </summary>
internal static class DamageHook
{
    private const string Label = "EnemyHealthContainer.RemoveHealthOnOwner(float, DamageInfo)";
    private static bool _installed;
    private static int _errors;
    private static int _calls, _boltHits;
    private static bool _sawCall, _sawBolt;

    public static bool Installed => _installed;

    public static void Install(Harmony harmony)
    {
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var method = typeof(EnemyHealthContainer).GetMethod(nameof(EnemyHealthContainer.RemoveHealthOnOwner), flags, null,
                new[] { typeof(float), typeof(DamageInfo) }, null);
            if (method == null)
            {
                ModLog.Warn($"Borrowed Time: {Label} not found in this game version; no clocks.");
                return;
            }

            if (!NativeCode.CanPatch(method, Label, out var why))
            {
                ModLog.Warn($"Borrowed Time: not patching {Label}: {why}. No clocks.");
                return;
            }

            ModLog.Step($"Borrowed Time: patching {Label} ({why})");
            harmony.Patch(method,
                prefix: new HarmonyMethod(AccessTools.Method(typeof(DamageHook), nameof(Prefix))),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(DamageHook), nameof(Postfix))));
            _installed = true;
            ModLog.Info($"Borrowed Time: damage hook on {Label} ({why}).");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {Label}: {ex.GetType().Name}: {ex.Message}. No clocks.");
        }
    }

    private static void Prefix(EnemyHealthContainer __instance, out float __state)
    {
        __state = -1f;
        if (!ClockSystem.IsHost || _errors >= 5) return;
        try
        {
            if (__instance != null) __state = __instance.CurrentHealth;
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    private static void Postfix(EnemyHealthContainer __instance, float amount, DamageInfo damageSource, float __state)
    {
        if (__state < 0f || __instance == null) return;
        try
        {
            _calls++;
            if (!_sawCall)
            {
                _sawCall = true;
                ModLog.Step("Borrowed Time: first enemy damage seen by the hook");
            }

            if (ClockSystem.Bursting) return; // our own burst: no loops

            float after = __instance.CurrentHealth;
            float lost = Math.Max(0f, __state - after);
            if (lost > 0f && ClockSystem.HasClock(__instance)) ClockSystem.OnDamage(__instance, lost);

            if (after <= 0f || damageSource == null) return;
            var spell = damageSource.TryCast<PlayerSpellDamageInfo>();
            if (spell == null || spell.Spell != Horatios.Host || !Horatios.IsHoratio(spell.OwnerClientId)) return;
            _boltHits++;
            if (!_sawBolt)
            {
                _sawBolt = true;
                ModLog.Info(FormattableString.Invariant(
                    $"Borrowed Time: first bolt hit seen (client {spell.OwnerClientId}, {amount:0.#} damage, {lost:0.#} health lost)."));
            }

            ClockSystem.OnBoltHit(__instance, spell.OwnerClientId, Time.time, spell.Element);
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    public static string Stats() => $"{_calls} enemy damage events, {_boltHits} bolt hits";

    private static void Fail(Exception ex)
    {
        _errors++;
        ModLog.ErrorThrottled("bt-hook", ex, Time.unscaledTime);
        if (_errors == 5) ModLog.Warn("Borrowed Time: damage hook turned off for this session after repeated errors.");
    }
}
