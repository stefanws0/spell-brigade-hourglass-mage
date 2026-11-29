namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;

/// <summary>
/// An in-game visual self-test (config Debug.VisualSelfTest, off). Once you are in a run as Horatio (solo or host),
/// it plays a script and saves one capture per step into BepInEx\HourglassCaptures\selftest_&lt;time&gt;\, then quits:
///  1. 3 s of baseline frame times; Last Grain (as Ctrl+G) with captures at 0.1, 2 and 6.1 s and the frame times
///     during the bubble (max and average ms, logged);
///  2. for Default, Fire, Ice, Lightning, Acid, Dark, Earth (101) and Air (103): the cog in flight, then watches pinned
///     on the 6 nearest enemies at pinned / 50 % / lethal. The element and the bank are forced on the VISUALS only
///     (<see cref="DebugElement"/>, <see cref="DebugFill"/>), so one run shows all of them;
///  3. a watch on the tallest enemy present, with the watch's height over the model's top logged;
///  4. with the Elements mod: the Orb really infused with Air (ImprovementsManager.AddSpellInfusion, as its Ctrl+Q
///     does), a capture of a watch over a lifted enemy and the gap logged.
/// Nothing here runs unless the setting is on; it never runs for clients.
/// </summary>
internal static class VisualSelfTest
{
    public static int? DebugElement;
    public static float? DebugFill;

    private static readonly int[] Elements = { 0, 1, 10, 3, 6, 15, 101, 103 };
    private static readonly string[] Names = { "Default", "Fire", "Ice", "Lightning", "Acid", "Dark", "Earth", "Air" };

    private static bool _done, _started;
    private static float _t0, _inRunSince = -1f, _waitUntil;
    private static int _step, _el;
    private static string _dir = "";
    private static readonly List<float> Frames = new();
    private static bool _recording;
    private static float _lifted = -1f;

    public static void Tick(float real)
    {
        if (_done || !ModConfig.VisualSelfTest.Value) return;
        // frame times, leaving out the frame a capture was taken in and the one after (a capture re-renders the cameras)
        if (_recording && Time.frameCount - DebugCapture.LastShotFrame > 1) Frames.Add(Time.unscaledDeltaTime * 1000f);
        if (!_started)
        {
            bool inRun = ClockSystem.IsHost && Horatios.LocalHoratio != null && Enemy.AllEnemies != null && Enemy.AllEnemies.Count > 0;
            if (!inRun)
            {
                _inRunSince = -1f;
                return;
            }

            if (_inRunSince < 0f) _inRunSince = real;
            if (real - _inRunSince < 6f) return; // let the run settle and enemies come
            _started = true;
            _t0 = real;
            _dir = $"selftest_{DateTime.Now:yyyyMMdd_HHmmss}";
            ModLog.Step($"Visual self-test: start (captures in HourglassCaptures\\{_dir}).");
        }

        try
        {
            Run(real);
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Visual self-test: step {_step} failed: {ex}");
            _step++;
            _waitUntil = real + 1f;
        }
    }

    private static void Shot(string tag) => DebugCapture.ShootInto(_dir, tag);

    private static void Run(float real)
    {
        if (real < _waitUntil) return;
        float t = real - _t0;
        switch (_step)
        {
            case 0: // baseline frame times
                Frames.Clear();
                _recording = true;
                Next(real, 3f);
                break;
            case 1:
                LogFrames("baseline (3 s, no bubble)");
                Frames.Clear();
                LastGrainSystem.DebugRequest = true; // as Ctrl+G
                Next(real, 0.1f);
                break;
            case 2: Shot("lastgrain_0.1s"); Next(real, 1.9f); break;
            case 3: Shot("lastgrain_2.0s"); Next(real, 4.1f); break;
            case 4:
                Shot("lastgrain_6.1s");
                Next(real, 2.5f);
                break;
            case 5:
                LogFrames("Last Grain (bubble open to close, capture frames left out)");
                _recording = false;
                _el = 0;
                Next(real, 0f);
                break;
            case 6: // per element: the cog in flight
                DebugElement = Elements[_el];
                DebugFill = null;
                _step = 7;
                _waitUntil = real;
                _flightDeadline = real + 6f;
                break;
            case 7:
                if (ProjectileLook.BoltInFlight(0.14f, 0.3f) || real > _flightDeadline) // about 0.15 s after launch: trail visible
                {
                    Shot($"bolt_{Names[_el]}");
                    _spinShots = _el <= 1 ? 2 : 0; // Default and Fire: two more, 60 ms apart, to measure the spin
                    ModLog.Info(FormattableString.Invariant($"Visual self-test: bolt_{Names[_el]} at game time {Time.time:0.000} s, cog angle {ProjectileLook.DebugSpin():0.0} deg."));
                    Next(real, 0.06f);
                }

                break;
            case 8 when _spinShots > 0:
                _spinShots--;
                Shot($"bolt_{Names[_el]}_spin{2 - _spinShots}");
                ModLog.Info(FormattableString.Invariant($"Visual self-test: bolt_{Names[_el]}_spin{2 - _spinShots} at game time {Time.time:0.000} s, cog angle {ProjectileLook.DebugSpin():0.0} deg."));
                _waitUntil = real + 0.06f;
                break;
            case 8:
                ClockSystem.DebugPinNearest(Time.time, schedule: false);
                ShowVanillaGlow(Elements[_el]); // the vanilla Orb's own glow for this element, next to Horatio
                DebugFill = 0.1f;
                Next(real, 0.35f);
                break;
            case 9: Shot($"watch_{Names[_el]}_pinned"); DebugFill = 0.5f; Next(real, 1.0f); break;
            case 10: Shot($"watch_{Names[_el]}_50"); DebugFill = 1f; Next(real, 0.9f); break;
            case 11:
                Shot($"watch_{Names[_el]}_lethal");
                DebugFill = null;
                Next(real, 1.5f); // let the clocks burst
                break;
            case 12:
                if (_ref != null) UnityEngine.Object.Destroy(_ref);
                _el++;
                _step = _el < Elements.Length ? 6 : 13;
                break;
            case 13: // the tallest enemy type, spawned next to Horatio, then pinned
                DebugElement = null;
                ModLog.Info($"Visual self-test: tall enemy: {SpawnTallest()}.");
                _step = 19;
                _waitUntil = real + 1.5f;
                break;
            case 19:
                var tall = ClockSystem.DebugPinTallest(Time.time);
                ModLog.Info($"Visual self-test: tallest enemy pinned: {tall}.");
                _step = 14; // the capture and the gap log (0.7.20 went on to step 20 = the end here)
                _waitUntil = real + 0.8f;
                break;
            case 14:
                Shot("watch_tallest");
                ClockSystem.LogWatchGaps("tallest");
                Next(real, 2.5f);
                break;
            case 15: // Air lift, with the Elements mod
                if (!ElementsLoaded())
                {
                    ModLog.Info("Visual self-test: the Elements mod isn't loaded; no Air-lift step.");
                    _step = 30;
                    break;
                }

                ModLog.Info($"Visual self-test: Air through the Elements mod's Ctrl+Q path: {InfuseAir()}.");
                _lifted = real + 20f;
                Next(real, 1f);
                break;
            case 16:
                ClockSystem.DebugPinNearest(Time.time, schedule: false);
                Next(real, 0.2f);
                break;
            case 17:
                if (ClockSystem.AnyLifted(0.3f))
                {
                    Shot("watch_air_lifted");
                    ClockSystem.LogWatchGaps("air lifted");
                    _step = 30;
                }
                else if (real > _lifted)
                {
                    Shot("watch_air_nolift_timeout");
                    ClockSystem.LogWatchGaps("air (no lift seen in 20 s)");
                    _step = 30;
                }
                else if (Time.frameCount % 120 == 0)
                {
                    _step = 16; // pin again: new bolts lift newly pinned enemies
                }

                break;
            // ---- the red upgrades (0.7.21)
            case 30: // Inheritance: a clocked enemy killed, its clock should jump within 4 m
                RedVariants.Grant(-1);
                RedVariants.Grant(RedVariantMath.Inheritance);
                _pinned = ClockSystem.DebugPinNearestOne(Time.time);
                ModLog.Info($"Visual self-test: Inheritance: pinned {_pinned}.");
                Next(real, 0.6f);
                break;
            case 31:
                ModLog.Info($"Visual self-test: Inheritance: killed the clocked enemy: {ClockSystem.DebugKillClocked()}.");
                Next(real, 0.4f);
                break;
            case 32:
                Shot("red_inheritance");
                ModLog.Info($"Visual self-test: Inheritance: {ClockSystem.Count} live clock(s) after the kill (1 = it jumped).");
                Next(real, 3.5f);
                break;
            case 33: // Chain Reaction x2: one clock bursts, two smaller clocks should appear nearby
                RedVariants.Grant(-1);
                RedVariants.Grant(RedVariantMath.ChainReaction);
                RedVariants.Grant(RedVariantMath.ChainReaction);
                _pinned = ClockSystem.DebugPinNearestOne(Time.time);
                ModLog.Info($"Visual self-test: Chain Reaction x2: pinned {_pinned}; waiting for its burst.");
                _chainBefore = -1;
                Next(real, 0.2f);
                break;
            case 34:
                if (ClockSystem.Count == 0 || real > _waitUntil + 6f)
                {
                    ModLog.Info($"Visual self-test: Chain Reaction: no clock left to watch ({ClockSystem.Count}).");
                    Next(real, 0f);
                }
                else if (ClockSystem.LastBurstAt > _t0 && Time.time - ClockSystem.LastBurstAt < 0.3f)
                {
                    Shot("red_chain_after_burst");
                    ModLog.Info($"Visual self-test: Chain Reaction: {ClockSystem.Count} clock(s) right after the burst (2 = chained).");
                    Next(real, 3.5f);
                }

                break;
            case 35: // Last Grain freeze: pin, open the dial, the hands must stop; then the ripple at the end
                RedVariants.Grant(-1);
                ClockSystem.DebugPinNearest(Time.time, schedule: false);
                LastGrainSystem.DebugRequest = true;
                Next(real, 1.5f);
                break;
            case 36:
                _frozenAt = ClockSystem.DebugProgress();
                Shot("red_lastgrain_frozen_a");
                Next(real, 1.5f);
                break;
            case 37:
                Shot("red_lastgrain_frozen_b");
                ModLog.Info(FormattableString.Invariant(
                    $"Visual self-test: Last Grain freeze: average clock progress {_frozenAt:0.000} then {ClockSystem.DebugProgress():0.000} 1.5 s later (equal = frozen); {ClockSystem.FrozenCount} frozen."));
                _waitUntil = real + 0.2f;
                _step = 38;
                break;
            case 38:
                if (LastGrainSystem.ActiveCenters.Count == 0 || real > _t0 + 600f)
                {
                    Shot("red_lastgrain_ripple");
                    ModLog.Info($"Visual self-test: Last Grain ended: {ClockSystem.Count} clock(s) left 0 s after (0 = all burst in the ripple).");
                    Next(real, 2f);
                }

                break;
            case 39: // Golden Volley (vanilla Burst on the host spell)
                RedVariants.Grant(1000);
                _flightDeadline = real + 6f;
                Next(real, 0.5f);
                break;
            case 40:
                if (ProjectileLook.BoltInFlight(0.1f, 0.3f) || real > _flightDeadline)
                {
                    Shot("red_golden_volley");
                    Next(real, 0.5f);
                }

                break;
            case 41: // the shop: the variant store with our cards (local Horatio)
                ModLog.Info($"Visual self-test: Insurance can't be checked solo (it needs a teammate); {RedVariants.Insurance.Count} teammate clocks.");
                ModLog.Info($"Visual self-test: variant shop: {RedVariants.DebugOfferShop()}.");
                Next(real, 2f);
                break;
            case 42:
                Shot("red_variant_shop");
                ModLog.Info($"Visual self-test: variant shop pick: {RedVariants.DebugPickChain()}.");
                Next(real, 1.5f);
                break;
            case 43:
                ModLog.Info($"Visual self-test: Chain Reaction stacks from the game after the shop pick: {RedVariants.GameStacks(RedVariantMath.ChainReaction)}.");
                RedVariants.Grant(-1);
                Next(real, 0.5f);
                break;
            default:
                _done = true;
                DebugElement = null;
                DebugFill = null;
                ModConfig.VisualSelfTest.Value = false; // one run only: the next start plays normally (BepInEx saves the file)
                ModLog.Step($"Visual self-test: done after {t:0} s; Debug.VisualSelfTest switched back off; quitting.");
                Application.Quit();
                break;
        }
    }

    private static float _flightDeadline;
    private static GameObject? _ref;

    /// <summary>
    /// A copy of the vanilla Orb variant's "Glow" (and core) renderers for the element, 1.5 m beside Horatio at watch
    /// height, so a capture has our colours and the game's side by side.
    /// </summary>
    private static void ShowVanillaGlow(int element)
    {
        try
        {
            if (_ref != null) UnityEngine.Object.Destroy(_ref);
            var me = Horatios.LocalHoratio != null ? Horatios.LocalHoratio.currentGameplayPlayer : null;
            var box = CharacterInfoDisplay.GetSpellData(SpellType.Orb)?.Configuration?.PrefabContainer;
            var prefab = box != null ? box.GetPrefab((ElementType)element) : null;
            if (me == null || prefab == null) return;
            _ref = new GameObject("HourglassMage_SelfTestVanillaOrb");
            _ref.transform.position = me.transform.position + me.transform.right * 1.5f + Vector3.up * 1.5f;
            foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r == null || r.gameObject.name != "Glow") continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null) continue;
                var go = new GameObject("Glow");
                go.transform.SetParent(_ref.transform, false);
                go.transform.localScale = Vector3.one * 1.2f;
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = r.sharedMaterial;
            }

            ModLog.Info($"Visual self-test: vanilla Orb glow for {Names[_el]} shown beside Horatio ('{prefab.name}').");
        }
        catch (Exception ex)
        {
            ModLog.Info($"Visual self-test: vanilla Orb glow failed: {ex.Message}");
        }
    }
    private static string _pinned = "";
    private static int _chainBefore;
    private static float _frozenAt;
    private static int _spinShots;

    /// <summary>Spawns the tallest enemy type of the registry (no bosses) 4 m from Horatio through EnemySpawner.SpawnEnemy.</summary>
    private static string SpawnTallest()
    {
        try
        {
            var sp = Singleton<EnemySpawner>.Instance;
            var reg = sp != null ? sp.enemyPrefabRegistry : null;
            var me = Horatios.LocalHoratio != null ? Horatios.LocalHoratio.currentGameplayPlayer : null;
            if (sp == null || reg == null || reg.Entries == null || me == null) return "no EnemySpawner / registry / player";
            Unity.Netcode.NetworkObject? best = null;
            float bestH = 0f;
            string bestName = "";
            foreach (var e in reg.Entries)
            {
                var p = e.Prefab;
                if (p == null) continue;
                string n = p.gameObject.name;
                if (n.IndexOf("boss", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                float h = 0f;
                foreach (var mf in p.GetComponentsInChildren<MeshFilter>(true))
                    if (mf != null && mf.sharedMesh != null) h = Math.Max(h, mf.sharedMesh.bounds.size.y * Math.Abs(mf.transform.lossyScale.y));
                foreach (var sm in p.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (sm != null) h = Math.Max(h, sm.localBounds.size.y * Math.Abs(sm.transform.lossyScale.y));
                if (h > 4f) continue; // bosses (0.7.20 picked the 6.8 m Squid end boss, 185 000 health)
                if (h > bestH)
                {
                    bestH = h;
                    best = p;
                    bestName = $"{e.Type} '{n}'";
                }
            }

            if (best == null) return "no enemy prefab with a mesh";
            var at = me.transform.position + me.transform.forward * 4f;
            sp.SpawnEnemy(best, at, EnemySpawnRotation.TowardsClosestPlayer);
            return FormattableString.Invariant($"spawned {bestName} (mesh about {bestH:0.00} m) 4 m from Horatio");
        }
        catch (Exception ex)
        {
            return "spawn failed: " + ex.Message;
        }
    }

    private static void Next(float real, float wait)
    {
        _step++;
        _waitUntil = real + wait;
    }

    private static void LogFrames(string what)
    {
        if (Frames.Count == 0) return;
        float max = 0f, sum = 0f;
        foreach (var f in Frames)
        {
            sum += f;
            if (f > max) max = f;
        }

        var sorted = new List<float>(Frames);
        sorted.Sort();
        float p99 = sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * 0.99f))];
        ModLog.Info(FormattableString.Invariant(
            $"Visual self-test: frame times {what}: {Frames.Count} frames, average {sum / Frames.Count:0.0} ms, 99th percentile {p99:0.0} ms, max {max:0.0} ms."));
    }

    /// <summary>Calls SpellBrigadeElements.Game.TestHotkeys.Infuse(Wind) by reflection (soft dependency).</summary>
    private static string InfuseAir()
    {
        try
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (a.GetName().Name != "SpellBrigadeElements") continue;
                var t = a.GetType("SpellBrigadeElements.Game.TestHotkeys");
                var m = t?.GetMethod("Infuse", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (m == null) return "TestHotkeys.Infuse not found";
                m.Invoke(null, new object[] { (ElementType)103 });
                return "called";
            }

            return "Elements not loaded";
        }
        catch (Exception ex)
        {
            return "failed: " + (ex.InnerException ?? ex).Message;
        }
    }

    private static bool ElementsLoaded()
    {
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            if (a.GetName().Name == "SpellBrigadeElements")
                return true;
        return false;
    }
}
