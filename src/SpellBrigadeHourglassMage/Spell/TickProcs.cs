namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine;

/// <summary>
/// 0.9.6 (Stefan): every damage-over-time tick of a wound sets off a MINI element effect that grows with the cog's
/// fill: s = lerp(Wound.TickProcMin, Wound.TickProcMax, ticks / MaxTicks). Not through the element effect classes
/// (whose numbers are the game's shared configs and whose combos chain and splash) but through the enemy's own
/// handlers with our small numbers, every DamageInfo tagged (<see cref="WoundSystem.WoundTag"/>), so no proc ever
/// counts as a tick or sets off the per-hit ricochet:
///  - Fire: FireEffectHandler.Burn (damage tick x s, the game's burn count and spacing, never a crit);
///  - Ice: IceEffectHandler.Chill (the game's chill duration x s, a small chill); never a freeze;
///  - Lightning: one arc (StartLightningChain with 1 ricochet, 0.5 x tick x s), at most once a second per wound;
///  - Acid: AcidEffectHandler.Poison (the game's duration and resistance reduction x s), once a second per wound;
///  - Dark: DarkEffectHandler.Corrupt (tick x s), capped so the ticks of one wound add at most half the enemy's
///    corruption threshold (ticks alone never corrupt);
///  - doubles: their single element, 1.25x; pairs: both singles at 0.7x; a Lightning pair's one arc also gives its
///    target the partner's mini at the vanilla ricochet factor (0.25, Dark 0.2); no splash, knockback or double strike;
///  - Earth (Elements mod): its own Execute with 0.3 x tick x s, once a second per enemy; Air (Elements 0.5.1): a
///    hop at 0.4 x s strength through its ElementScale, no thud, once a second per wound, never on bosses.
/// </summary>
internal static class TickProcs
{
    private const int Fire = 1, Lightning = 3, Acid = 6, Ice = 10, Dark = 15;
    private static ElementEffectConfiguration? _cfg;
    private static float _nextCfgLook;
    private static readonly Dictionary<long, float> EarthAt = new();
    private static readonly HashSet<int> LoggedPairs = new();
    private static string? _scaleText;
    private static Dictionary<int, float> _scaleMap = new();
    private static int _logged;

    /// <summary>Per wound: the last Lightning arc and Acid poison, the corruption its ticks added.</summary>
    public sealed class State
    {
        public float LightningAt = -10f, AcidAt = -10f, AirAt = -10f, Corruption, LastDarkStep, Fill;
    }

    public static void Run(Wound<WoundSystem.Refs> w, float tick, ulong owner, IPlayerStats stats, float maxTicks, float now)
    {
        if (tick <= 0f) return;
        var hc = w.Payload.Health;
        var handlers = hc != null && hc.ElementEffectExecutor != null ? hc.ElementEffectExecutor.elementEffectHandlers : null;
        if (hc == null) return;
        float fill = maxTicks > 0 ? Mathf.Clamp01(w.Ticks / maxTicks) : 0f;
        float s = Mathf.Lerp(SpellConfig.TickProcMin.Value, SpellConfig.TickProcMax.Value, fill);
        int v = (int)w.Payload.Element;
        if (SpellConfig.ElementProcScale.Value != _scaleText)
        {
            _scaleText = SpellConfig.ElementProcScale.Value;
            _scaleMap = ElementScale.Parse(_scaleText);
        }

        s *= ElementScale.For(_scaleMap, v); // (the per-element balance is already in the tick damage)
        var st = w.Payload.Procs;
        st.Fill = fill;

        // Earth and Air (the Elements mod's values)
        if (v is 101 or 102)
        {
            Earth(w, hc, tick * s * (v == 102 ? 1.25f : 1f), owner, stats, now, (ElementType)v);
            return;
        }

        if (v is 103 or 104)
        {
            Air(w, hc, tick, s, owner, stats, now, v == 104);
            return;
        }

        // 0.9.23: the Elements mod's pairs (Lightning + Air = 111 ...): each half fires, the Lightning arc included
        if (ModPairs.Halves(v) is { } mp)
        {
            if (LoggedPairs.Add(v)) ModLog.Info($"Borrowed Time: tick procs for the Elements mod's pair {v}: {mp.First} and {mp.Second}, each at {SpellConfig.TickPairFactor.Value:0.##}.");
            float pf = SpellConfig.TickPairFactor.Value;
            foreach (int half in new[] { mp.First, mp.Second })
            {
                if (half == ModPairs.Earth) Earth(w, hc, tick * s * pf, owner, stats, now, (ElementType)ModPairs.Earth);
                else if (half == ModPairs.Air) Air(w, hc, tick * pf, s, owner, stats, now, false, (ElementType)ModPairs.Air);
                else if (handlers != null) One(w, handlers, hc, half, tick * s * pf, owner, stats, now, st, false, 0);
            }

            return;
        }

        if (handlers == null) return;

        var split = ElementLook.Split(v);
        if (split == null) return;
        var (a, b) = split.Value;
        if (a == b)
        {
            One(w, handlers, hc, a, tick * s * 1.25f, owner, stats, now, st, isDouble: true, partner: 0);
            return;
        }

        // a pair: both at 0.7; a Lightning pair's arc carries the other half to its target
        int partner = a == Lightning ? b : b == Lightning ? a : 0;
        float pair = SpellConfig.TickPairFactor.Value; // 0.9.22: 1 (was 0.7)
        One(w, handlers, hc, a, tick * s * pair, owner, stats, now, st, false, a == Lightning ? partner : 0);
        One(w, handlers, hc, b, tick * s * pair, owner, stats, now, st, false, b == Lightning ? partner : 0);
    }

    private static void One(Wound<WoundSystem.Refs> w, ElementEffectHandlers h, HealthContainer hc, int e, float amount,
        ulong owner, IPlayerStats stats, float now, State st, bool isDouble, int partner)
    {
        // 0.9.23 (NREs inside the game's Burn and StartLightningChain on a dying enemy): only on a live, active enemy
        if (hc == null || hc.WasCollected || hc.CurrentHealth <= 0f || !hc.gameObject.activeInHierarchy) return;
        var cfg = Config();
        switch (e)
        {
            case Fire:
            {
                var fh = h.fireEffectHandler;
                if (fh == null) return;
                int burns = cfg?.FireEffectConfiguration != null ? cfg.FireEffectConfiguration.NumberOfBurns : 3;
                float every = cfg?.FireEffectConfiguration != null ? cfg.FireEffectConfiguration.SecondsBetweenBurns : 0.5f;
                var info = WoundSystem.NewWoundInfo(owner, stats, amount, ElementType.Fire);
                var fc = new FireEffectConfig(amount, burns, every, info, false, isDouble ? FireTheme.FireDouble : FireTheme.Fire);
                WoundSystem.WithPaying(() => fh.Burn(fc));
                Count(w, isDouble ? "FireDouble burn" : "Fire burn");
                break;
            }
            case Ice:
            {
                var ih = h.iceEffectHandler;
                if (ih == null) return;
                float dur = (cfg?.IceEffectConfiguration != null ? cfg.IceEffectConfiguration.ChillDuration : 2f) * Ratio(amount, w);
                float chill = 0.15f * Ratio(amount, w);
                var info = WoundSystem.NewWoundInfo(owner, stats, amount, ElementType.Ice);
                WoundSystem.WithPaying(() => ih.Chill(dur, chill, info, hc));
                Count(w, "Ice chill");
                // 0.9.10 (TickFinishMode): near full (or Always) a small freeze chance, half the vanilla freeze, its immunity respected
                if (TickFinish.Unlocked(SpellConfig.TickFinish.Value, st.Fill, SpellConfig.TickNearFullAt.Value))
                {
                    var dc = cfg?.IceDoubleEffectConfiguration;
                    float fdur = (dc != null ? dc.FreezeDuration : 1.5f) * 0.5f;
                    float imm = dc != null ? dc.FreezeImmunityDuration : 3f;
                    float baseChance = dc != null ? dc.FreezeChanceBase : 0.1f;
                    float chance = baseChance > 1.5f ? TickFinish.FreezeChance * 100f : TickFinish.FreezeChance; // the game's scale (0-1 or %)
                    WoundSystem.WithPaying(() => ih.TryFreeze(fdur, imm, chance, hc));
                    Count(w, "Ice freeze try");
                }
                break;
            }
            case Acid:
            {
                if (now - st.AcidAt < SpellConfig.TickProcEvery.Value) return;
                st.AcidAt = now;
                var ah = h.acidEffectHandler;
                if (ah == null) return;
                float r = Ratio(amount, w);
                float dur = (cfg?.AcidEffectConfiguration != null ? cfg.AcidEffectConfiguration.AcidDuration : 3f) * r;
                float red = (cfg?.AcidEffectConfiguration != null ? cfg.AcidEffectConfiguration.ResistanceReduction : 0.1f) * r;
                WoundSystem.WithPaying(() => ah.Poison(dur, red));
                Count(w, "Acid poison");
                break;
            }
            case Dark:
            {
                var dh = h.darkEffectHandler;
                if (dh == null) return;
                var calc = dh.calculator;
                float threshold = CorruptionCalculator.CorruptionThreshold;
                if (calc == null || threshold <= 0f) return;
                // a wound's ticks add at most half the corruption threshold: what each tick added is measured on the
                // enemy's own calculator, and none is sent once the next would pass half
                float before = calc.CorruptionValue;
                // 0.9.10 (TickFinishMode): near full (or Always) the ticks may corrupt fully; otherwise half the threshold at most
                bool finish = TickFinish.Unlocked(SpellConfig.TickFinish.Value, st.Fill, SpellConfig.TickNearFullAt.Value);
                if (!finish && (st.Corruption + st.LastDarkStep > 0.5f * threshold || before + st.LastDarkStep >= threshold))
                {
                    Count(w, "Dark capped");
                    return;
                }

                float amt = amount;
                var info = WoundSystem.NewWoundInfo(owner, stats, amt, ElementType.Dark);
                WoundSystem.WithPaying(() => dh.Corrupt(amt, info, CorruptionElementBehaviour.UseDarkElement));
                float added = Mathf.Max(0f, calc.CorruptionValue - before);
                st.Corruption += added;
                st.LastDarkStep = Mathf.Max(st.LastDarkStep, added);
                Count(w, before < threshold && calc.CorruptionValue >= threshold ? "Dark FULL corruption" : "Dark corrupt");
                break;
            }
            case Lightning:
            {
                if (now - st.LightningAt < Mathf.Max(SpellConfig.TickProcEvery.Value, SpellConfig.LightningArcEvery.Value)) return;
                st.LightningAt = now;
                var lh = h.lightningEffectHandler;
                if (lh == null) return;
                float dmg = 0.5f * amount;
                var info = WoundSystem.NewWoundInfo(owner, stats, dmg, ElementType.Lightning);
                Il2CppSystem.Action<SpellTarget>? onBounce = null;
                if (SpellConfig.LightningArcCogs.Value && !w.Payload.ArcCog)
                {
                    // 0.9.23 option B: every enemy the arc jumps to gets a small cog (and the partner's mini, for pairs)
                    int p0 = partner;
                    float pAmt = amount * (partner == Dark ? 0.2f : 0.25f);
                    try
                    {
                        onBounce = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<SpellTarget>>(new Action<SpellTarget>(t =>
                        {
                            if (p0 != 0) OnBounce(w, t, p0, pAmt, owner, stats);
                            var thc = t != null ? t._HealthContainer_k__BackingField?.TryCast<HealthContainer>() : null;
                            if (thc != null) WoundSystem.OnArcBounce(w, thc, Time.time);
                        }));
                    }
                    catch (Exception ex)
                    {
                        ModLog.InfoOnce("bt-arc-cogs", $"Borrowed Time: tick arcs can't plant cogs ({ex.Message}).");
                    }
                }
                else if (partner != 0)
                {
                    float factor = partner == Dark ? 0.2f : 0.25f;
                    int p = partner;
                    try
                    {
                        onBounce = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<SpellTarget>>(new Action<SpellTarget>(t => OnBounce(w, t, p, amount * factor, owner, stats)));
                    }
                    catch (Exception ex)
                    {
                        ModLog.InfoOnce("bt-arc-bounce", $"Borrowed Time: the arc can't carry its partner element ({ex.Message}); the arc alone.");
                    }
                }

                // 0.9.23 (an NRE inside the game's StartLightningChain on a dying enemy): only from a live, active enemy
                if (hc.CurrentHealth <= 0f || !hc.gameObject.activeInHierarchy || !lh.isActiveAndEnabled) return;
                WoundSystem.WithPaying(() => lh.StartLightningChain(hc, dmg, SpellConfig.LightningTickBounces.Value, info, onBounce!));
                Count(w, partner != 0 ? "Lightning arc (+partner)" : "Lightning arc");
                break;
            }
        }
    }

    private static System.Reflection.MethodInfo? _scaleSet, _scaleReset;
    private static bool _scaleLooked;

    /// <summary>
    /// Air (Elements 0.5.1's ElementScale, by reflection): a 40 % hop at a full cog (strength 0.4 x s), no landing thud,
    /// once a second per wound, never on bosses; the hit through the enemy's executor with the scale set around it.
    /// Elements older than 0.5.1: no Air ticks (logged once).
    /// </summary>
    /// <summary>An Earth crack (the Elements mod's own Execute, 0.3x), at most one per EarthTickCooldown per enemy.</summary>
    private static void Earth(Wound<WoundSystem.Refs> w, HealthContainer hc, float amount, ulong owner, IPlayerStats stats, float now, ElementType element)
    {
        long key = w.Enemy;
        if (EarthAt.TryGetValue(key, out var last) && now - last < SpellConfig.EarthTickCooldown.Value) return;
        EarthAt[key] = now;
        if (EarthAt.Count > 512) EarthAt.Clear();
        var exec = hc.ElementEffectExecutor;
        if (exec == null) return;
        float dmg = 0.3f * amount;
        var info = WoundSystem.NewWoundInfo(owner, stats, dmg, element);
        WoundSystem.RememberWoundEarth(hc.transform.position);
        WoundSystem.WithPaying(() => exec.Execute(dmg, info, hc));
        Count(w, "Earth crack");
    }

    private static void Air(Wound<WoundSystem.Refs> w, HealthContainer hc, float tick, float s, ulong owner, IPlayerStats stats, float now, bool isDouble, ElementType? element = null)
    {
        if (!_scaleLooked)
        {
            _scaleLooked = true;
            var t = Type.GetType("SpellBrigadeElements.ElementScale, SpellBrigadeElements");
            _scaleSet = t?.GetMethod("Set", new[] { typeof(float), typeof(bool) });
            _scaleReset = t?.GetMethod("Reset", Type.EmptyTypes);
            ModLog.Info(_scaleSet != null && _scaleReset != null
                ? "Borrowed Time: Air tick procs use the Elements mod's ElementScale (a small hop, no thud)."
                : "Borrowed Time: no Elements ElementScale (Elements older than 0.5.1): Air wounds' ticks set off nothing.");
        }

        if (_scaleSet == null || _scaleReset == null) return;
        var st = w.Payload.Procs;
        if (now - st.AirAt < SpellConfig.TickProcEvery.Value) return;
        var ehc = hc.TryCast<EnemyHealthContainer>();
        if (ehc != null && ehc.IsBoss) return; // never on bosses
        var exec = hc.ElementEffectExecutor;
        if (exec == null) return;
        st.AirAt = now;
        float dmg = tick * s * (isDouble ? 1.25f : 1f);
        var info = WoundSystem.NewWoundInfo(owner, stats, dmg, element ?? w.Payload.Element);
        WoundSystem.WithPaying(() =>
        {
            try
            {
                _scaleSet.Invoke(null, new object[] { 0.4f * s, true });
                exec.Execute(dmg, info, hc);
            }
            finally
            {
                _scaleReset.Invoke(null, null);
            }
        });
        Count(w, "Air hop");
    }

    /// <summary>The arc's one target gets the partner element's mini (Fire burn, Ice chill, Acid poison, Dark corrupt).</summary>
    private static void OnBounce(Wound<WoundSystem.Refs> w, SpellTarget? t, int partner, float amount, ulong owner, IPlayerStats stats)
    {
        try
        {
            var hc = t != null ? t._HealthContainer_k__BackingField : null;
            var h = t != null ? t.elementEffectHandlers : null;
            if (hc == null || h == null || hc.CurrentHealth <= 0f) return;
            // a fresh state: the bounce target's own cooldowns and cap don't belong to this wound
            One(w, h, hc, partner, amount, owner, stats, Time.time, new State(), false, 0);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-arc-partner", ex, Time.realtimeSinceStartup, 30f);
        }
    }

    /// <summary>The mini's share of the full effect: the amount against the wound's own tick (s, times 1.25 or 0.7).</summary>
    private static float Ratio(float amount, Wound<WoundSystem.Refs> w)
    {
        float tick = w.Payload.LastTick;
        return tick > 0f ? Mathf.Clamp(amount / tick, 0f, 2f) : 0.5f;
    }

    private static void Count(Wound<WoundSystem.Refs> w, string what)
    {
        var d = w.Payload.ProcsBy;
        d[what] = (d.TryGetValue(what, out var n) ? n : 0) + 1;
    }

    private static ElementEffectConfiguration? Config()
    {
        if (_cfg != null || Time.realtimeSinceStartup < _nextCfgLook) return _cfg;
        _nextCfgLook = Time.realtimeSinceStartup + 10f;
        try
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppType.Of<ElementEffectConfiguration>()))
            {
                _cfg = o.TryCast<ElementEffectConfiguration>();
                if (_cfg != null) break;
            }

            if (_cfg != null && _logged++ == 0)
                ModLog.Info(
                    $"Borrowed Time: tick procs read the game's element configs: burns {_cfg.FireEffectConfiguration?.NumberOfBurns} every {_cfg.FireEffectConfiguration?.SecondsBetweenBurns:0.##} s, " +
                    $"chill {_cfg.IceEffectConfiguration?.ChillDuration:0.##} s, acid {_cfg.AcidEffectConfiguration?.AcidDuration:0.##} s / {_cfg.AcidEffectConfiguration?.ResistanceReduction:0.##}, " +
                    $"ricochets {_cfg.LightningEffectConfiguration?.NumberOfLightningRicochets}.");
        }
        catch (Exception ex)
        {
            ModLog.InfoOnce("bt-elemcfg", $"Borrowed Time: the game's element configs aren't readable ({ex.Message}); the tick procs use defaults.");
        }

        return _cfg;
    }
}
