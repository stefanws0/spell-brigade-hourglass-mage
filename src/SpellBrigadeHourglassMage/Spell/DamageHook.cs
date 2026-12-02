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
            InstallProps(harmony, flags);
            InstallBoltScale(harmony, flags);
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {Label}: {ex.GetType().Name}: {ex.Message}. No clocks.");
        }
    }

    /// <summary>
    /// 0.9.23 (Stefan: cogs on scroll boxes and other structures): breakable props (BreakableProp) and other targets
    /// have the base HealthContainer, whose RemoveHealthOnOwner the enemy hook doesn't see. The same hook on the base
    /// method, for anything that is neither an enemy's nor a player's health (those have their own overrides).
    /// </summary>
    private static void InstallProps(Harmony harmony, BindingFlags flags)
    {
        const string label = "HealthContainer.RemoveHealthOnOwner(float, DamageInfo)";
        try
        {
            var method = typeof(HealthContainer).GetMethod(nameof(HealthContainer.RemoveHealthOnOwner), flags, null, new[] { typeof(float), typeof(DamageInfo) }, null);
            if (method == null || !NativeCode.CanPatch(method, label, out var why))
            {
                ModLog.Warn($"Borrowed Time: not patching {label}; cogs don't stick to scroll boxes and other structures.");
                return;
            }

            harmony.Patch(method,
                prefix: new HarmonyMethod(AccessTools.Method(typeof(DamageHook), nameof(PropPrefix))),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(DamageHook), nameof(PropPostfix))));
            ModLog.Info($"Borrowed Time: damage hook on {label} ({why}): structures take cogs too.");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {label}: {ex.Message}; structures take no cogs.");
        }
    }

    private static bool IsStructure(HealthContainer hc) =>
        hc.TryCast<EnemyHealthContainer>() == null && hc.TryCast<PlayerHealthContainer>() == null;

    private static void PropPrefix(HealthContainer __instance, out float __state)
    {
        __state = -1f;
        try
        {
            if (__instance != null && IsStructure(__instance)) PrefixCore(__instance, out __state);
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    // the base method names its parameter damageInfo (the enemy override: damageSource); Harmony binds by name
    private static void PropPostfix(HealthContainer __instance, float amount, DamageInfo damageInfo, float __state)
    {
        if (__state >= 0f) PostfixCore(__instance, amount, damageInfo, __state);
    }

    private static void Prefix(EnemyHealthContainer __instance, out float __state) => PrefixCore(__instance, out __state);

    private static void Postfix(EnemyHealthContainer __instance, float amount, DamageInfo damageSource, float __state) =>
        PostfixCore(__instance, amount, damageSource, __state);

    private static void PrefixCore(HealthContainer __instance, out float __state)
    {
        __state = -1f;
        if (!WoundSystem.IsHost || _errors >= 5) return;
        try
        {
            if (__instance != null) __state = __instance.CurrentHealth;
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    private static void PostfixCore(HealthContainer __instance, float amount, DamageInfo damageSource, float __state)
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

            if (WoundSystem.Paying) return; // our own payout / ricochet: never recorded again

            float after = __instance.CurrentHealth;
            float lost = Math.Max(0f, __state - after);
            var spellInfo = damageSource != null ? damageSource.TryCast<PlayerSpellDamageInfo>() : null;
            // 0.9.3: the wound's own procs (its ricochet's bounces, the effects of its small hits and pop: tagged) and
            // the Earth bursts of a wound's Earth pop never feed a wound or stick a cog
            bool woundProc = WoundSystem.IsWoundHit(spellInfo);
            bool burst = ElementsMod.Bursting;
            bool woundBurst = burst && WoundSystem.FromWoundEarth(__instance.transform.position);
            if (woundProc || woundBurst)
            {
                if (lost > 0f && WoundSystem.HasWound(__instance))
                    WoundSystem.OnSuppressed(__instance, woundBurst ? "Earth burst of a wound's pop" : $"{(spellInfo != null ? spellInfo.Element : ElementType.None)} proc of a wound");
                return;
            }

            // a hit on a wounded enemy (any source; damage-over-time ticks don't count) adds a tick
            if (lost > 0f && !DotGuard.Active && WoundSystem.HasWound(__instance)) WoundSystem.OnDamage(__instance, lost, SourceKey(damageSource), Kind(damageSource, burst), PlayerOf(damageSource));
            // Dark (toggle): a corrupted wounded enemy's damage to other enemies goes into its own wound
            if (lost > 0f && damageSource != null)
            {
                var fromEnemy = damageSource.TryCast<EnemyDamageInfo>();
                if (fromEnemy != null) WoundSystem.OnEnemyDealtDamage(fromEnemy.AttackerObjectId, lost);
            }

            if (after <= 0f || damageSource == null || burst) return; // an Earth burst is no cog hit
            var spell = spellInfo;
            if (spell == null || spell.Spell != Horatios.Host || !Horatios.IsHoratio(spell.OwnerClientId)) return;
            // 0.9.10 (Stefan: cogs "jumped" to other mobs with a plain Default cog): only the bolt's own hit sticks a cog.
            // Other hits that carry Horatio's spell (a Dark-corrupted enemy attacking its neighbours, the Elements mod's
            // Air thud/slam and Earth bursts, effects of other spells) count at most as a tick, never as a new cog:
            // they're recognised while they run (CogHitGuard, the Elements mod's DamageSource) and by their element,
            // which is never the spell's own (the corrupted attack and the Air landing deal Element None)
            string? notBolt = NotBolt(spell);

            if (notBolt != null)
            {
                if (_loggedNotBolt++ < 8) ModLog.Info($"Borrowed Time: no cog from {notBolt} on '{__instance.gameObject.name}' (only the bolt's own hit sticks one).");
                return;
            }

            _boltHits++;
            if (!_sawBolt)
            {
                _sawBolt = true;
                ModLog.Info(FormattableString.Invariant(
                    $"Borrowed Time: first bolt hit seen (client {spell.OwnerClientId}, {amount:0.#} damage, {lost:0.#} health lost)."));
            }

            // 0.9.22 co-op: a client's Horatio. The host may not see his bolt leave, so his hit starts the cast
            // (+1 cog, Haste) when none of his was seen just now
            ProjectileLook.CastFromHit(spell.OwnerClientId, __instance.transform.position, spell.Element);
            bool split = ProjectileLook.SplitIds.Contains(spell.SpellId.ToString());
            WoundSystem.OnCogHit(__instance, spell.OwnerClientId, Time.time, spell.Element, directHit: true,
                scale: split ? SpellConfig.SplitBoltScale.Value : 1f); // 0.9.29: a split bolt's cog is smaller
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    /// <summary>
    /// Why a hit carrying Horatio's spell isn't the bolt's own hit (a corrupted enemy's attack, a chain bounce, the
    /// Elements mod's thuds and bursts, a hit of another element), or null when it is.
    /// </summary>
    private static string? NotBolt(PlayerSpellDamageInfo spell)
    {
        string? notBolt = CogHitGuard.Active ? "a corrupted enemy's attack"
            : CogHitGuard.Bounce && !SpellConfig.LightningBouncesStick.Value ? "a Lightning chain bounce"
            : ElementsMod.SourceNow;
        if (notBolt != null) return notBolt;
        var stats = Horatios.Get(spell.OwnerClientId)?.stats;
        var own = stats != null ? stats.GetElement(Horatios.Host) : spell.Element;
        return spell.Element != own ? $"a {spell.Element} hit (the spell is {own})" : null;
    }

    /// <summary>
    /// 0.9.27 (Stefan, option A): the per-element factor on Borrowed Time's own bolt hit. HealthContainer.TryToDamage is
    /// where a hitbox hands over a hit, on the machine that dealt it; it goes on to TakeDamage, which removes the health
    /// and runs the element's effects with the same amount (the burn is a share of it, the chain starts from it). So
    /// scaling the amount here scales the hit, its burn and its chain once; burn ticks and chain bounces come in through
    /// RemoveHealth and never pass here again. The wound's own hits (tagged, or paid while Paying) are scaled where
    /// they're made and are skipped.
    /// </summary>
    private static void InstallBoltScale(Harmony harmony, BindingFlags flags)
    {
        const string label = "HealthContainer.TryToDamage(float, DamageInfo, bool)";
        try
        {
            var method = typeof(HealthContainer).GetMethod(nameof(HealthContainer.TryToDamage), flags, null,
                new[] { typeof(float), typeof(DamageInfo), typeof(bool) }, null);
            if (method == null || !NativeCode.CanPatch(method, label, out var why))
            {
                ModLog.Warn($"Borrowed Time: not patching {label}; the element factor covers the wound's damage only.");
                return;
            }

            harmony.Patch(method, prefix: new HarmonyMethod(AccessTools.Method(typeof(DamageHook), nameof(BoltScalePrefix))));
            ModLog.Info($"Borrowed Time: bolt-hit hook on {label} ({why}): the element factor scales the bolt hit, its burn and its chain.");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {label}: {ex.Message}; the element factor covers the wound's damage only.");
        }
    }

    private static int _scaled, _scaleErrors;

    // Harmony binds by name: TryToDamage(float amount, DamageInfo damageInfo, bool hitIsCritical)
    private static void BoltScalePrefix(ref float amount, DamageInfo damageInfo)
    {
        if (_scaleErrors >= 5 || WoundSystem.Paying || damageInfo == null) return;
        try
        {
            if (ElementsMod.Bursting) return;
            var spell = damageInfo.TryCast<PlayerSpellDamageInfo>();
            if (spell == null || WoundSystem.IsWoundHit(spell)) return;
            if (spell.Spell != Horatios.Host || !Horatios.IsHoratio(spell.OwnerClientId)) return;
            bool own = spell.Element != ElementType.None && NotBolt(spell) == null;
            float f = BoltScale.HitFactor(SpellConfig.ElementScalesBoltHit.Value, own, WoundSystem.ElementFactor(spell.Element));
            if (ProjectileLook.SplitIds.Contains(spell.SpellId.ToString())) f *= SpellConfig.SplitBoltScale.Value; // 0.9.29: a Split red's child bolt
            if (f == 1f) return;
            if (_scaled++ < 3)
                ModLog.Info(FormattableString.Invariant($"Borrowed Time: {spell.Element} bolt hit x{f:0.##} ({amount:0.#} -> {amount * f:0.#})."));
            amount *= f;
        }
        catch (Exception ex)
        {
            if (++_scaleErrors == 5) ModLog.Warn("Borrowed Time: bolt-hit scaling turned off for this session after repeated errors.");
            ModLog.ErrorThrottled("bt-boltscale", ex, Time.unscaledTime);
        }
    }

    /// <summary>Who dealt the damage, for "1 tick per source per 0.1 s": the player, the attacking enemy, or the kind of damage.</summary>
    private static long SourceKey(DamageInfo? d)
    {
        if (d == null) return 0;
        var p = d.TryCast<PlayerDamageInfo>();
        if (p != null) return 1_000_000L + (long)p.OwnerClientId;
        var e = d.TryCast<EnemyDamageInfo>();
        if (e != null) return 2_000_000L + (long)e.AttackerObjectId;
        return d.GetIl2CppType().Name.GetHashCode();
    }

    /// <summary>0.9.22: the player who dealt it (for the teammate tick weight), or null for any other source.</summary>
    private static ulong? PlayerOf(DamageInfo? d)
    {
        var p = d?.TryCast<PlayerDamageInfo>();
        return p != null ? p.OwnerClientId : null;
    }

    /// <summary>What kind of hit it was, for the per-second wound log.</summary>
    private static int _loggedNotBolt;

    private static string Kind(DamageInfo? d, bool burst)
    {
        if (d == null) return "unknown";
        if (burst) return "Earth burst";
        var s = d.TryCast<PlayerSpellDamageInfo>();
        if (s != null) return $"{s.Spell}{(s.Element != ElementType.None ? " " + s.Element : "")}";
        if (d.TryCast<EnemyDamageInfo>() != null) return "enemy";
        return d.GetIl2CppType().Name;
    }

    public static string Stats() => $"{_calls} enemy damage events, {_boltHits} bolt hits, {_scaled} bolt hits scaled";

    private static void Fail(Exception ex)
    {
        _errors++;
        ModLog.ErrorThrottled("bt-hook", ex, Time.unscaledTime);
        if (_errors == 5) ModLog.Warn("Borrowed Time: damage hook turned off for this session after repeated errors.");
    }
}
