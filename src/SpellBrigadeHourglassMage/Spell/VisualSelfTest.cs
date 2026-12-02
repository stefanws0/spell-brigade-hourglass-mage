namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;

/// <summary>
/// An in-game visual self-test (config Debug.VisualSelfTest, off). Once you are in a run as Horatio (solo or host),
/// it plays a script for Temporal Wound and saves one capture per step into
/// BepInEx\HourglassCaptures\selftest_&lt;time&gt;\, then switches itself off and quits:
///  1. 3 s of baseline frame times; Last Grain (as Ctrl+G) with captures at 0.1, 2 and 6.1 s and its frame times;
///  2. Default: the cog in flight, then cogs stuck in the 3 nearest enemies at 0 %, 50 % and full fill, and the pop;
///  3. every element (Fire, Ice, Lightning, Acid, Dark, Earth 101, Air 103), then every combo (the 15 vanilla doubles
///     and pairs, EarthDouble 102, AirDouble 104): the cog in flight and a stuck cog at 50 %, with the vanilla Orb's
///     own glow for that element beside Horatio and a log line of its colours and effects; Lightning waits for a ricochet;
///  4. the red upgrades: an Overkill jump, a Chain bounce at depth 1 and 2, a hasted Horatio (solo Haste).
/// The element and the fill are forced on the VISUALS only (<see cref="DebugElement"/>, <see cref="DebugFill"/>).
/// </summary>
internal static partial class VisualSelfTest
{
    public static int? DebugElement;

    /// <summary>0.9.13: the cogs stay where they are (not following their enemy), so the flicker frames show the same cog.</summary>
    public static bool ParkCogs;
    public static float? DebugFill;

    private static readonly int[] Elements = { 0, 1, 10, 3, 6, 15, 101, 103, 2, 4, 5, 7, 8, 9, 11, 12, 13, 14, 16, 17, 18, 19, 20, 102, 104,
        105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 0 };

    private static readonly string[] Names =
    {
        "Default", "Fire", "Ice", "Lightning", "Acid", "Dark", "Earth", "Air", "FireDouble", "LightningDouble", "FireLightning",
        "AcidDouble", "AcidFire", "AcidLightning", "IceDouble", "FireIce", "AcidIce", "IceLightning", "DarkDouble", "DarkFire",
        "DarkLightning", "AcidDark", "DarkIce", "EarthDouble", "AirDouble",
        // 0.9.23: the Elements mod's pairs
        "EarthFire", "EarthLightning", "EarthAcid", "EarthIce", "EarthDark", "AirFire", "AirLightning", "AirAcid", "AirIce", "AirDark", "EarthAir",
        "Default (end)", // the last pair's ticks get their full 3.5 s too
    };

    /// <summary>From here on <see cref="Elements"/> are the combos (doubles and pairs): no pop wait, one log line each.</summary>
    private const int FirstCombo = 8;

    private static bool _done, _started;
    private static float _t0, _inRunSince = -1f, _waitUntil, _deadline;
    private static int _step, _el;
    private static string _dir = "";
    private static readonly List<float> Frames = new();
    private static bool _recording;
    private static GameObject? _ref;
    private static float _mark;
    private static bool _shotRicochet, _shotFire, _shotEnd;
    private static float _closedAt = -1f, _lastReal;
    private static int _flick;
    private static readonly int[] BoltElements = { 0, 1, 10, 3, 6, 15, 16, 101, 103, 5 };
    private static readonly string[] BoltNames = { "Default", "Fire", "Ice", "Lightning", "Acid", "Dark", "DarkDouble", "Earth", "Air", "FireLightning" };

    // 0.9.17: the side-by-side sheet: the vanilla Sawblade, our thrown cog and our stuck cog, same zoom, per element
    private static readonly int[] LineupElements = { 0, 1, 10, 3, 6, 15, 16, 101, 103, 5 };
    private static readonly string[] LineupNames = { "Default", "Fire", "Ice", "Lightning", "Acid", "Dark", "DarkDouble", "Earth", "Air", "FireLightning" };
    private static GameObject? _lineup;
    private static CogVisual? _lineThrown;
    private static Transform? _lineThrownHolder;
    private static StuckCog? _lineStuck;
    private static Vector3 _lineCentre, _lineStuckAt;
    private static GameObject? _lineSparks, _lineVanilla;
    private static bool _spinDone, _beatShot;
    private static float _lineSpin;
    // 0.9.23 (Stefan: check every element combo): every single, double and pair, the Elements mod's included
    private static readonly int[] WoundElements = { 0, 1, 10, 3, 6, 15, 101, 103, 2, 4, 5, 7, 8, 9, 11, 12, 13, 14, 16, 17, 18, 19, 20, 102, 104,
        115, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114 }; // EarthAir not last (its close-up went missing twice)
    private static readonly string[] WoundNames =
    {
        "Default", "Fire", "Ice", "Lightning", "Acid", "Dark", "Earth", "Air", "FireDouble", "LightningDouble", "FireLightning",
        "AcidDouble", "AcidFire", "AcidLightning", "IceDouble", "FireIce", "AcidIce", "IceLightning", "DarkDouble", "DarkFire",
        "DarkLightning", "AcidDark", "DarkIce", "EarthDouble", "AirDouble",
        "EarthAir", "EarthFire", "EarthLightning", "EarthAcid", "EarthIce", "EarthDark", "AirFire", "AirLightning", "AirAcid", "AirIce", "AirDark",
    };
    private static bool _pauseLogged, _kitLogged;
    private static float _pausedSince = -1f, _nextPick;

    public static float LastRicochetAt = -10f;
    public static float LastBounceAt = -10f;
    public static int LastBounceDepth;
    public static float LastOverkillAt = -10f;

    /// <summary>0.9.17: a hard watchdog, ticked from the runner in every scene: the game always closes itself.</summary>
    public static void Watchdog(float real)
    {
        if (_done || !ModConfig.VisualSelfTest.Value) return;
        int wd = ModConfig.SelfTestWatchdogMinutes.Value;
        if (wd > 0 && real > wd * 60f)
        {
            _done = true;
            ModConfig.VisualSelfTest.Value = false;
            ModLog.Warn($"Visual self-test: watchdog: not done after {wd} min (step {_step}); Debug.VisualSelfTest switched off; quitting.");
            SelfTestAutoRun.RestoreAndQuit();
        }
    }

    public static void Tick(float real)
    {
        if (_done || !ModConfig.VisualSelfTest.Value) return;
        if (_recording && Time.frameCount - DebugCapture.LastShotFrame > 1) Frames.Add(Time.unscaledDeltaTime * 1000f);
        if (!_started)
        {
            // 0.9.21: a balance run as a vanilla wizard (Debug.SelfTestCharacter) starts with any wizard in the run
            bool vanillaRun = ModConfig.SelfTestCharacter.Value >= 0 && ModConfig.SelfTestScope.Value == SelfTestScopeMode.Soak;
            bool inRun = (vanillaRun ? IsServer() : WoundSystem.IsHost && Horatios.LocalHoratio != null) && Enemy.AllEnemies != null && Enemy.AllEnemies.Count > 0;
            if (!inRun)
            {
                _inRunSince = -1f;
                return;
            }

            if (_inRunSince < 0f) _inRunSince = real;
            if (real - _inRunSince < 6f) return;
            _started = true;
            _t0 = real;
            _dir = $"selftest_{DateTime.Now:yyyyMMdd_HHmmss}";
            ModLog.Step($"Visual self-test: start (captures in HourglassCaptures\\{_dir}).");
            // 0.9.15: the merged skins (Pocket Watch 1001, Candle Clock 1002, Cuckoo Clock 1003) and their toggles
            var skins = new List<string>();
            foreach (var sk in SpellBrigadeHourglassMage.Core.Skins.All)
                if (sk != SpellBrigadeHourglassMage.Core.Skins.Sandglass)
                    skins.Add($"{sk.Key} {sk.SkinId} {(ModConfig.SkinEnabled(sk.SkinId) ? "on" : "off")}");
            ModLog.Info($"Visual self-test: skins: {string.Join(", ", skins)}; registered with the character: {(CharacterSetup.BuiltSkins.Length > 0 ? CharacterSetup.BuiltSkins : "none yet")}.");
            // 0.9.21: Horatio's passive in the run (the game's own character stat)
            try
            {
                var st = Horatios.LocalHoratio?.stats;
                if (st != null) ModLog.Info($"Visual self-test: Horatio's {ModConfig.PassiveStat.Value} in the run: {st.GetCharacterValue(ModConfig.PassiveStat.Value):0.##} (passive {ModConfig.PassiveValue.Value:+0.##;-0.##}).");
            }
            catch (Exception ex)
            {
                ModLog.Info($"Visual self-test: couldn't read the passive stat ({ex.Message}).");
            }
        }

        // 0.9.5: the game paused (a level-up screen is open): the whole test waits, its real-time waits pushed on, so no
        // shot is taken of a frozen frame
        float step = _lastReal > 0f ? real - _lastReal : 0f;
        _lastReal = real;
        // 0.9.13: the level-up banner (LevelUpEffectsTrigger's effect playing) doesn't pause the game, but covers the
        // shots: wait it out the same way
        if (Time.timeScale < 0.01f || LevelUpShowing(real))
        {
            // 0.9.17: unattended (SelfTestAutoRun), nobody picks the level-up card: after 2 s pick one the game's way
            if (Time.timeScale < 0.01f)
            {
                if (_pausedSince < 0f) _pausedSince = real;
                // (the store is picked by StoreWatch, which runs in every scene while the self-test is armed)
            }

            _waitUntil += step;
            _deadline += step;
            if (!_pauseLogged)
            {
                _pauseLogged = true;
                ModLog.Info("Visual self-test: the game is paused (a level-up?); waiting with the shots.");
            }

            return;
        }

        _pausedSince = -1f;
        if (!_kitLogged)
        {
            _kitLogged = true;
            ModLog.Info(TestKitBlocks(out var kit) ? $"Visual self-test: {kit}; Chain and Haste will be skipped." : "Visual self-test: no Test Kit health change; Chain and Haste will run.");
        }

        TickLineup();
        TickChecks();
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

    private static void Next(float real, float wait)
    {
        _step++;
        _waitUntil = real + wait;
    }

    private static void Run(float real)
    {
        if (_step == 301 && ModConfig.SelfTestSingleTarget.Value) KeepOneEnemy();
        // 0.9.28: a long check of the screen during a matrix: a capture every 5 s, with the bolt and guard counts
        if (_step == 310 && ModConfig.SelfTestBurstCaptures.Value && real >= _nextLongShot)
        {
            _nextLongShot = real + 5f;
            var (splits, ours, leaks) = ProjectileLook.DebugCounts();
            ModLog.Info($"Visual self-test: long capture {_longShot}: {ours} bolt(s) of ours flying, {splits} split, {leaks} still showing the Orb; " +
                        $"shrunk bolts' cogs hidden {ProjectileLook.TinyHidden}, cog guard hits {CogGuard.Hits}, pop shakes {WoundSystem.PopShakes.Allowed}/{WoundSystem.PopShakes.Skipped} skipped.");
            Shot($"long_{_longShot++:000}");
        }

        if (real < _waitUntil) return;
        float now = Time.time;
        if (ModConfig.SelfTestScope.Value == SelfTestScopeMode.TickProcs && _step < 100) _step = 100;
        if (ModConfig.SelfTestScope.Value == SelfTestScopeMode.WoundOnly && _step < 200) _step = 200;
        if (ModConfig.SelfTestScope.Value == SelfTestScopeMode.Soak && _step < 300) _step = 300;
        switch (_step)
        {
            // ---- 0.9.8: WoundOnly scope: 0 / 50 / 100 % cogs per element (the teeth glow), then a full cog's flicker
            case 200:
                VariantDetailsGuard.Check(); // 0.9.12: the escape menu's details rows for our red upgrades
                _el = 0;
                ModLog.Info("Visual self-test: scope WoundOnly: cogs at 0 / 50 / 100 % for ten elements, then the flicker.");
                Next(real, 1.5f); // 0.9.17 (0.9.16 review: the Default shot had no cogs): let the run settle first
                break;
            case 201:
                if (_el >= WoundElements.Length)
                {
                    _step = 203;
                    break;
                }

                WoundSystem.DebugClearWounds();
                DebugElement = WoundElements[_el];
                DebugFill = null;
                WoundSystem.DebugWoundVisible(now, 3);
                WoundSystem.DebugSetTicks(0, WoundSystem.MaxTicks / 2, WoundSystem.MaxTicks);
                // 0.9.20: the stick's spark burst and punch live 0.4 s: a close-up right after the cogs stick
                _step = _el == 0 ? 219 : 202;
                _waitUntil = real + (_el == 0 ? 0.08f : 0.7f);
                _deadline = real + 3f;
                break;
            case 219:
                var stuckNow = WoundSystem.DebugFullestCog();
                if (stuckNow.HasValue) DebugCapture.CloseUp(_dir, "stick_burst_0.08s", stuckNow.Value.Centre, stuckNow.Value.Radius * 3f);
                ModLog.Info($"Visual self-test: stick burst close-up {(stuckNow.HasValue ? "taken" : "skipped (no cog yet)")}.");
                _step = 202;
                _waitUntil = real + 0.6f;
                break;
            case 202:
                // 0.9.17: only once the cogs are there (the first wounds can take a moment to stick)
                if (WoundSystem.DebugFullestCog() == null && real < _deadline)
                {
                    _waitUntil = real + 0.1f;
                    break;
                }

                Shot($"woundonly_{WoundNames[_el]}");
                // 0.9.17: and a close-up of the full cog (the teeth edge on the tooth tips only)
                var full = WoundSystem.DebugFullestCog();
                bool close = full.HasValue && DebugCapture.CloseUp(_dir, $"closeup_{WoundNames[_el]}", full.Value.Centre, full.Value.Radius * 1.8f);
                ModLog.Info($"Visual self-test: WoundOnly {WoundNames[_el]} ({WoundElements[_el]}): cogs at 0 / 50 / 100 %{(close ? ", close-up of the full cog" : ", no close-up")}.");
                _el++;
                _step = 201;
                _waitUntil = real + 0.1f;
                break;
            case 203: // the flicker: one full Lightning cog (its blue edge reads best), three frames 0.1 s apart
                WoundSystem.DebugClearWounds();
                DebugElement = 3;
                WoundSystem.DebugWoundVisible(now, 1);
                WoundSystem.DebugSetTicks(WoundSystem.MaxTicks);
                _flick = 0;
                _step = 205;
                _waitUntil = real + 0.7f;
                break;
            case 205: // park it: the three frames show the same cog in the same place, only its edge flickering
                ParkCogs = true;
                _step = 204;
                _waitUntil = real + 0.15f;
                break;
            case 204:
                Shot($"woundonly_flicker_{_flick}");
                var fc = WoundSystem.DebugFullestCog(); // 0.9.17: and a close-up, the edge wide enough to measure
                if (fc.HasValue) DebugCapture.CloseUp(_dir, $"flicker_close_{_flick}", fc.Value.Centre, fc.Value.Radius * 1.8f);
                _flick++;
                _waitUntil = real + 0.1f;
                if (_flick >= 4)
                {
                    ParkCogs = false;
                    WoundSystem.DebugClearWounds();
                    DebugElement = null;
                    _el = 0;
                    _step = 210; // 0.9.14: the flying cogs and the vanilla comparison
                }

                break;

            // ---- 0.9.14: the flying cog per element (in flight, normal camera; crops offline), then vanilla beside it
            case 210:
                if (_el >= BoltElements.Length)
                {
                    DebugElement = null;
                    _step = 212;
                    break;
                }

                DebugElement = BoltElements[_el];
                _deadline = real + 6f;
                _step = 211;
                break;
            case 211:
                // 0.9.17 (0.9.16 review: every second shot showed the previous element's bolt): a bolt of this element
                var bolt = ProjectileLook.BoltOf(BoltElements[_el], 0.02f, 0.6f); // round 1: the horde is close, bolts hit within 0.1 s
                if (bolt != null || real > _deadline)
                {
                    Shot($"boltcore_{BoltNames[_el]}");
                    if (bolt != null) DebugCapture.CloseUp(_dir, $"boltclose_{BoltNames[_el]}", bolt.position, SpellConfig.BoltSize.Value * 1.4f);
                    else ModLog.Info($"Visual self-test: no {BoltNames[_el]} bolt in flight within 6 s.");
                    _el++;
                    _step = 210;
                    _waitUntil = real + 0.1f;
                }

                break;
            case 212:
                ModLog.Info($"Visual self-test: vanilla comparison (Sawblade right, Magic Missile = Orb left): {ShowVanillaPair()}.");
                _step = 213;
                _waitUntil = real + 0.6f;
                break;
            case 213:
                Shot("vanilla_sawblade_orb");
                if (_ref != null) UnityEngine.Object.Destroy(_ref);
                _el = 0;
                DebugElement = null;
                _step = 214;
                break;
            case 214: // 0.9.17: the side-by-side sheet per element
                if (_el >= LineupElements.Length)
                {
                    ClearLineup();
                    _step = 230; // 0.9.23: then the Lightning arcs, the Chain bounce and the streak close-ups
                    break;
                }

                ModLog.Info($"Visual self-test: side by side ({LineupNames[_el]}): {ShowLineup(LineupElements[_el])}.");
                _step = 215;
                _waitUntil = real + 1.0f;
                break;
            case 215:
                if (_lineup != null) DebugCapture.CloseUp(_dir, $"lineup_{LineupNames[_el]}", _lineCentre, 1.7f);
                if (_lineup != null) DebugCapture.CloseUp(_dir, $"lineup_ours_{LineupNames[_el]}", (_lineCentre + _lineStuckAt) / 2f, 0.85f);
                if (_lineup != null) DebugCapture.CloseUp(_dir, $"lineup_stuck_{LineupNames[_el]}", _lineStuckAt, 0.62f);
                // round 6 review: the parked flicker cog was hidden behind the player: 6 frames of the free-standing
                // stuck Lightning cog here, 0.12 s apart, the camera still
                // 0.9.18: the spin check: 3 close-ups of the thrown cog 0.05 s apart (body vs core/swirl rotation)
                // round 6: Default's swirl is a smooth yellow glow the check can't track: Lightning's blue wisps it can
                if (LineupElements[_el] == 3 && _lineup != null && !_spinDone)
                {
                    _spinDone = true;
                    SpinCheckBegin();
                    _step = 217;
                    _waitUntil = real + 0.3f;
                    break;
                }

                if (LineupElements[_el] == 3 && _lineup != null)
                {
                    _flick = 0;
                    _step = 216;
                    _waitUntil = real + 0.12f;
                    break;
                }

                _el++;
                _step = 214;
                _waitUntil = real + 0.1f;
                break;
            case 217:
                if (SpinCheckStep(real))
                {
                    _step = 215; // then this element's flicker frames as usual
                    _waitUntil = real + 0.3f;
                }

                break;
            case 216:
                DebugCapture.CloseUp(_dir, $"lineflicker_{_flick}", _lineStuckAt, 0.62f);
                _flick++;
                _waitUntil = real + 0.12f;
                if (_flick >= 6)
                {
                    _el++;
                    _step = 214;
                }

                break;

            // ---- 0.9.23 (Stefan: "the small snake that splits into 2 is completely glowing"): Lightning with Chain:
            // the thrown cog's streak in flight, the tick arcs between enemies and the Chain bounce after a pop, close up
            case 230:
                WoundSystem.DebugClearWounds();
                WoundUpgrades.Grant(WoundVariants.Chain);
                DebugElement = 3;
                _flick = 0;
                _deadline = real + 6f;
                ModLog.Info($"Visual self-test: arcs and streak: Lightning with Chain (SoftTrail {SpellConfig.SoftTrail.Value}, LightningTickBounces {SpellConfig.LightningTickBounces.Value}, LightningArcEvery {SpellConfig.LightningArcEvery.Value}).");
                _step = 231;
                break;
            case 231: // the streak: three frames of a Lightning bolt in flight, wide enough for its trail
                var lb = ProjectileLook.BoltOf(3, 0.05f, 0.6f);
                if (lb != null)
                {
                    DebugCapture.CloseUp(_dir, $"streak_{_flick}", lb.position, SpellConfig.BoltSize.Value * 3f);
                    _flick++;
                    _waitUntil = real + 0.07f;
                }
                else _waitUntil = real + 0.03f;

                if (_flick >= 3 || real > _deadline)
                {
                    WoundSystem.DebugWoundVisible(now, 3);
                    WoundSystem.DebugSetTicks(WoundSystem.MaxTicks, WoundSystem.MaxTicks, WoundSystem.MaxTicks);
                    _flick = 0;
                    _step = 232;
                    _waitUntil = real + 0.8f;
                }

                break;
            case 232: // the tick arcs: six frames over 1.5 s around the fullest cog
                var ac = WoundSystem.DebugFullestCog();
                if (ac.HasValue) DebugCapture.CloseUp(_dir, $"tickarc_{_flick}", ac.Value.Centre, 2.6f);
                _flick++;
                _waitUntil = real + 0.25f;
                if (_flick >= 6)
                {
                    _flick = 0;
                    _bounceSeen = LastBounceAt;
                    _deadline = real + 6f;
                    _step = 233;
                }

                break;
            case 233: // the Chain bounce: once a pop bounces, five frames 0.06 s apart where it popped
                if (LastBounceAt > _bounceSeen && _flick < 5)
                {
                    var bc = WoundSystem.DebugFullestCog();
                    var centre = bc.HasValue ? bc.Value.Centre : Camera.main != null ? Camera.main.transform.position + Camera.main.transform.forward * 8f : Vector3.zero;
                    DebugCapture.CloseUp(_dir, $"chainbounce_{_flick}", centre, 3f);
                    Shot($"chainbounce_wide_{_flick}");
                    _flick++;
                    _waitUntil = real + 0.06f;
                    break;
                }

                if (_flick >= 5 || real > _deadline)
                {
                    ModLog.Info($"Visual self-test: arcs and streak done ({(_flick > 0 ? _flick + " bounce frames" : "no Chain bounce seen")}).");
                    WoundUpgrades.Grant(-1);
                    WoundSystem.DebugClearWounds();
                    DebugElement = null;
                    _step = 240; // 0.9.23: then a cog on a scroll box / structure
                    break;
                }

                _waitUntil = real + 0.03f;
                break;

            // ---- 0.9.23 (Stefan: cogs on scroll boxes and other structures, their dot too): one cog on the nearest
            // structure; after its life it must have taken damage (dot ticks and the pop) or be broken
            case 240:
            {
                var (sh, before, name) = WoundSystem.DebugWoundStructure(now, LocalPlayerPos());
                _structure = sh;
                _structureBefore = before;
                _structureName = name;
                ModLog.Info($"Visual self-test: structure: {(sh != null ? $"cog on '{name}' ({before:0} health)" : name)}.");
                if (sh == null)
                {
                    _step = 999;
                    break;
                }

                var sc = WoundSystem.DebugFullestCog();
                if (sc.HasValue) DebugCapture.CloseUp(_dir, "structure_cog", sc.Value.Centre, 1.4f);
                _step = 241;
                _waitUntil = real + SpellConfig.WoundDuration.Value + 1.2f;
                break;
            }
            case 241:
            {
                bool gone = _structure == null || _structure.WasCollected || !_structure.gameObject.activeInHierarchy || _structure.CurrentHealth <= 0f;
                float after = gone ? 0f : _structure!.CurrentHealth;
                bool pass = gone || after < _structureBefore;
                ModLog.Info($"Visual self-test: structure check {(pass ? "PASS" : "FAIL")}: '{_structureName}' {_structureBefore:0} -> {(gone ? "broken" : after.ToString("0"))}.");
                _structure = null;
                _step = 999;
                break;
            }

            // ---- 0.9.17: Soak: the run plays on its own for 75 s (early-game damage for the Test Kit's log)
            case 300:
                // 0.9.21 balance: first up to the start level (XP, as the Test Kit's +1 level hotkey; StoreWatch picks)
                if (ModConfig.SelfTestStartLevel.Value > 0 && WoundSystem.PartyLevel() < ModConfig.SelfTestStartLevel.Value)
                {
                    AddLevel();
                    _waitUntil = real + 0.6f;
                    break;
                }

                foreach (var g in ModConfig.SelfTestGrants.Value.Split(',', StringSplitOptions.RemoveEmptyEntries))
                    if (int.TryParse(g.Trim(), out var gv)) WoundUpgrades.Grant(gv);
                ModLog.Info($"Visual self-test: scope Soak: 75 s from run time {Time.timeSinceLevelLoad:0} s at party level {WoundSystem.PartyLevel()} " +
                            $"as character {(ModConfig.SelfTestCharacter.Value >= 0 ? ModConfig.SelfTestCharacter.Value.ToString() : "Horatio")} (PopMinTicks {SpellConfig.PopMinTicks.Value}, " +
                            $"Cooldown {SpellConfig.Cooldown.Value}, BoltDamageFactor {SpellConfig.BoltDamageFactor.Value}, DotFraction {SpellConfig.DotFraction.Value}).");
                KitListVariants();
                if (!ModConfig.SelfTestVariants.Value.TrimStart().StartsWith("~")) KitGrantVariants();
                if (ModConfig.SelfTestMatrix.Value)
                {
                    KitHold(true); // 0.9.23: no end boss, no elite waves during the measurement (Test Kit 0.3.22+)
                    _el = 0;
                    SpellBrigadeHourglassMage.Game.LevelFreezePatch.Frozen = true; // the same level for every element
                    _step = 310; // 0.9.23 (Stefan: balance every element and pair)
                    break;
                }

                if (ModConfig.SelfTestReleaseCheck.Value)
                {
                    _step = 350; // 0.9.29: Earth Last Grain, then icons (if on), then the cheat-death save
                    _waitUntil = real + 2f;
                    break;
                }

                if (ModConfig.SelfTestIconCaptures.Value)
                {
                    // 0.9.29: the 21 aligned icons in the game's UI (HUD slot, level-up card, stores)
                    _iconEl = 0;
                    _step = 341;
                    _waitUntil = real + 2f;
                    break;
                }

                if (ModConfig.SelfTestBurstCaptures.Value)
                {
                    // 0.9.28: the screen during a busy stretch (Stefan: whole-screen glitches with Split x3 + Explosion)
                    _burstShot = 0;
                    _soakEnd = real + 75f;
                    _step = 330;
                    _waitUntil = real + 20f;
                    break;
                }

                _step = 301;
                _waitUntil = real + 75f;
                break;
            // ---- 0.9.29 release checks: Last Grain with an Earth spell (the salmon dial), then the cheat-death save
            case 350:
                KitForce("Earth");
                ModLog.Info("Visual self-test: release check: Earth on the spell; 6 s of Earth bolts (their cracks load the Elements mod's materials) before Last Grain.");
                _step = 351;
                _waitUntil = real + 6f;
                break;
            case 351:
                _lgRound++;
                _lgShots = 0;
                ModLog.Info($"Visual self-test: release check: Last Grain bubble {_lgRound} (spell {(_lgRound == 1 ? "Earth" : "Ice")}).");
                LastGrainSystem.DebugRequest = true;
                _step = 352;
                _waitUntil = real + 0.05f;
                break;
            case 352:
            {
                float age = GrainAge(now);
                float[] at = { 0.3f, 1.5f, 3f, 5f };
                var me = Horatios.LocalHoratio?.currentGameplayPlayer;
                if (_lgShots < at.Length && age >= at[_lgShots] && me != null)
                {
                    string tag = FormattableString.Invariant($"release_lg{_lgRound}_{at[_lgShots]:0.0}s");
                    DebugCapture.CloseUp(_dir, tag + "_close", me.transform.position, LastGrainSystem.Radius * 1.15f);
                    if (_lgShots == 1) Shot(tag + "_screen");
                    _lgShots++;
                }

                bool open = LastGrainSystem.LocalState?.State == SpellBrigadeHourglassMage.Core.GrainState.Active;
                if (_lgShots >= at.Length && !open || real > _waitUntil + 20f)
                {
                    ModLog.Info($"Visual self-test: release check: bubble {_lgRound}: {_lgShots} close-ups; {BrassDialVisual.TemplateInfo()}.");
                    if (_lgRound < 2)
                    {
                        KitForce("Ice");
                        _step = 351;
                        _waitUntil = real + 4f;
                        break;
                    }

                    if (ModConfig.SelfTestIconCaptures.Value)
                    {
                        _iconEl = 0;
                        _step = 341;
                    }
                    else _step = 360;

                    _waitUntil = real + 2f;
                }

                break;
            }
            case 360:
            {
                // the save: god mode off for this step only (in memory; the Test Kit's file is never written)
                _godWas = KitGod(false);
                CheatDeathHook.Save.Reset();
                var hc = Horatios.LocalHoratio?.currentGameplayPlayer?.GetComponent<GameplayPlayer>()?.HealthContainer;
                var ph = hc?.TryCast<PlayerHealthContainer>();
                if (ph == null)
                {
                    ModLog.Warn("Visual self-test: release check: cheat-death: no local Horatio health; skipped.");
                    KitGod(_godWas);
                    _step = 301;
                    break;
                }

                float cur = ph.CurrentHealth;
                try
                {
                    ph.RemoveHealthOnOwner(cur * 2f, new EnemyDamageInfo());
                }
                catch (Exception ex)
                {
                    ModLog.Warn($"Visual self-test: release check: cheat-death hit 1 threw {ex.Message}.");
                }

                ModLog.Info(FormattableString.Invariant(
                    $"Visual self-test: release check: cheat-death hit 1 ({cur * 2f:0} on {cur:0}): health now {ph.CurrentHealth:0}, saves {CheatDeathHook.Save.Saves}, ") +
                    FormattableString.Invariant($"save ready {CheatDeathHook.Save.Ready(now)}, Last Grain {LastGrainSystem.LocalState?.State}."));
                _step = 361;
                _waitUntil = real + 0.25f;
                break;
            }
            case 361:
            {
                var me = Horatios.LocalHoratio?.currentGameplayPlayer;
                if (me != null) DebugCapture.CloseUp(_dir, "release_cheatdeath_saved", me.transform.position, LastGrainSystem.Radius * 1.15f);
                Shot("release_cheatdeath_saved_screen");
                ModLog.Info($"Visual self-test: release check: cheat-death after hit 1: Last Grain {LastGrainSystem.LocalState?.State}, immune {CheatDeathHook.Save.Immune(now)}, blocked so far {CheatDeathHook.Blocked}.");
                _step = 362;
                _waitUntil = real + 1.5f; // past the 0.5 s immunity, well inside the 180 s cooldown
                break;
            }
            case 362:
            {
                var ph = Horatios.LocalHoratio?.currentGameplayPlayer?.GetComponent<GameplayPlayer>()?.HealthContainer?.TryCast<PlayerHealthContainer>();
                float cur = ph != null ? ph.CurrentHealth : -1f;
                try
                {
                    ph?.RemoveHealthOnOwner(Math.Max(cur, 1f) * 2f, new EnemyDamageInfo());
                }
                catch (Exception ex)
                {
                    ModLog.Warn($"Visual self-test: release check: cheat-death hit 2 threw {ex.Message}.");
                }

                ModLog.Info(FormattableString.Invariant(
                    $"Visual self-test: release check: cheat-death hit 2 ({Math.Max(cur, 1f) * 2f:0} on {cur:0}, within the cooldown): health now {(ph != null ? ph.CurrentHealth : -1f):0}, saves {CheatDeathHook.Save.Saves} (1 = the second hit went through)."));
                _step = 363;
                _waitUntil = real + 2.5f;
                break;
            }
            case 363:
                Shot("release_cheatdeath_second_hit");
                KitGod(_godWas);
                ModLog.Info($"Visual self-test: release check done (god mode back to {_godWas}).");
                _step = 301;
                _waitUntil = real + 2f;
                break;
            case 341:
            {
                if (_iconEl >= IconElements.Length)
                {
                    ModLog.Info($"Visual self-test: icon captures done ({_iconShots} store captures).");
                    DebugElement = null;
                    _step = ModConfig.SelfTestReleaseCheck.Value ? 360 : 301;
                    _waitUntil = real + 5f;
                    break;
                }

                int el = IconElements[_iconEl];
                DebugElement = el;
                KitForce(KitName(el));
                ModLog.Info($"Visual self-test: icon captures with {KitName(el)}.");
                _step = 342;
                _waitUntil = real + 2.5f;
                break;
            }
            case 342:
            {
                string n = KitName(IconElements[_iconEl]);
                IconShot($"icon_hud_{n}");
                PendingShots.Enqueue($"icon_levelup_{n}");
                AddLevel(); // the level-up cards (a store of type LevelUp)
                _step = 343;
                _waitUntil = real + 3f;
                break;
            }
            case 343:
            case 344:
            {
                string n = KitName(IconElements[_iconEl]);
                try
                {
                    var sm = NetworkSingleton<StoreManager>.Instance;
                    if (_step == 343)
                    {
                        PendingShots.Enqueue($"icon_redstore_{n}");
                        sm.OfferStoreToAllPlayers(StoreType.Variant);
                    }

                }
                catch (Exception ex)
                {
                    ModLog.Warn($"Visual self-test: couldn't open a store for the icon captures ({ex.Message}).");
                }

                _step = 345; // 0.9.29: no infusion store (picking in it threw NotImplementedException and it stayed open)
                _waitUntil = real + 4f;
                break;
            }
            case 345:
                _iconEl++;
                _step = 341;
                _waitUntil = real + 1f;
                break;
            case 330:
            {
                var (splits, ours, leaks) = ProjectileLook.DebugCounts();
                ModLog.Info($"Visual self-test: burst capture {_burstShot}: {ours} bolt(s) of ours flying, {splits} split, {leaks} still showing the Orb; " +
                            $"pop shakes {WoundSystem.PopShakes.Allowed} shown, {WoundSystem.PopShakes.Skipped} skipped; split bolts dressed {ProjectileLook.SplitCogs}, pooled restored {ProjectileLook.Restored}; shrunk bolts' cogs hidden {ProjectileLook.TinyHidden}, cog guard hits {CogGuard.Hits}.");
                Shot($"burst_{_burstShot:00}");
                if (_burstShot % 4 == 1)
                {
                    var sb = ProjectileLook.DebugSplitBolt();
                    if (sb != null) DebugCapture.CloseUp(_dir, $"splitbolt_{_burstShot:00}", sb.position, SpellConfig.BoltSize.Value * 1.6f);
                }

                if (++_burstShot >= 16)
                {
                    _step = 301;
                    _waitUntil = _soakEnd;
                    break;
                }

                _waitUntil = real + 0.25f;
                break;
            }
            case 310:
                // 0.9.23: a plain (no element) control window before every element, so the run-time drift (enemies get
                // tougher, less overkill) cancels out: each element is read against the control just before it
                // 0.9.23: a window with a boss (or mini-boss) alive is flagged invalid; the parser leaves it out
                if (BossAlive(out var bossName))
                    ModLog.Info($"Visual self-test: matrix window INVALID (boss '{bossName}' alive) at run time {Time.timeSinceLevelLoad:0} s.");
                if (_matrixControl)
                {
                    ModLog.Info($"Visual self-test: matrix element Control (0) done at run time {Time.timeSinceLevelLoad:0} s: {WoundSystem.DebugPopStats()}.");
                    _matrixControl = false;
                    // 0.9.27: after the no-reds reference; 0.9.29: '>' stages, one after every 2nd control (2 no-reds controls first)
                    if (ModConfig.SelfTestVariants.Value.TrimStart().StartsWith("~"))
                    {
                        _controlsDone++;
                        bool stagedSpec = ModConfig.SelfTestVariants.Value.Contains('>');
                        if (stagedSpec ? _controlsDone % 2 == 0 : _controlsDone == 1) KitGrantVariants();
                    }
                }
                else if (_el > 0)
                    ModLog.Info($"Visual self-test: matrix element {Names[_el - 1]} ({Elements[_el - 1]}) done at run time {Time.timeSinceLevelLoad:0} s: {WoundSystem.DebugPopStats()}.");

                // 0.9.23 (Stefan: never a second weapon in a measurement): one attack only, checked every window
                if (!OneAttackOnly(out var spells))
                {
                    ModLog.Warn($"Visual self-test: matrix ABORTED: more than one attack equipped ({spells}); Abstinence x3 didn't hold.");
                    KitHold(false);
                    DebugElement = null;
                    _step = 301;
                    break;
                }

                if (_el == 0) ModLog.Info($"Visual self-test: matrix: attacks equipped: {spells} (one attack only: OK).");
                if (_el >= Elements.Length - 1) // the last entry is the padding Default
                {
                    // 0.9.23: the whole list again for the next pass (Debug.SelfTestMatrixPasses)
                    if (++_matrixPass < Math.Max(1, ModConfig.SelfTestMatrixPasses.Value))
                    {
                        _el = string.IsNullOrWhiteSpace(ModConfig.SelfTestMatrixElements.Value) || MatrixSkips(0) ? 1 : 0; // Default (0) itself is the control; 0.9.29: '0' listed = a plain window again each pass (per-red shares)
                        ModLog.Info($"Visual self-test: matrix pass {_matrixPass + 1}.");
                    }
                    else
                    {
                        DebugElement = null;
                        KitHold(false);
                        _step = 301;
                        break;
                    }
                }

                // 0.9.23: only the listed elements (Debug.SelfTestMatrixElements), when given
                if (!_matrixControlDone && MatrixSkips(_el))
                {
                    _el++;
                    _waitUntil = real;
                    break;
                }

                WoundSystem.DebugResetPopStats();
                ModLog.Info($"Visual self-test: matrix: {ClearEnemies()} enemies cleared for the next window.");
                if (!_matrixControlDone)
                {
                    // the control first
                    DebugElement = null;
                    KitForce("None"); // 0.9.27: Horatio's bolt too (it carried no element in the matrix before)
                    _matrixControl = true;
                    _matrixControlDone = true;
                    ModLog.Info($"Visual self-test: matrix element Control (0) from run time {Time.timeSinceLevelLoad:0} s.");
                    _waitUntil = real + 30f;
                    break;
                }

                _matrixControlDone = false;
                DebugElement = Elements[_el] == 0 ? null : Elements[_el];
                // 0.9.23: a vanilla wizard's matrix: its starting spell gets the element through the Test Kit (0.3.19+)
                // 0.9.27: Horatio's too: before, only his cogs were forced to the element and his bolt hit plain, so the
                // game's own effects of an infused bolt hit (burn, chain, ...) were never in his numbers
                KitForce(KitName(Elements[_el]));
                ModLog.Info($"Visual self-test: matrix element {Names[_el]} ({Elements[_el]}) from run time {Time.timeSinceLevelLoad:0} s.");
                _el++;
                _waitUntil = real + 30f;
                break;
            case 301:
                ModLog.Info($"Visual self-test: Soak done: {WoundSystem.DebugPopStats()} (grants '{ModConfig.SelfTestGrants.Value}'); " +
                            $"shrunk bolts' cogs hidden {ProjectileLook.TinyHidden}, cog guard hits {CogGuard.Hits}, split bolts dressed {ProjectileLook.SplitCogs}.");
                _step = 999;
                break;

            // ---- 0.9.6: TickProcs scope: one wound per element and combo, its tick procs logged, no captures
            case 100:
                _el = 0;
                ModLog.Info("Visual self-test: scope TickProcs: one wound per element for 3.5 s each (the last one pops first).");
                Next(real, 0f);
                break;
            case 101:
                if (_el >= Elements.Length)
                {
                    DebugElement = null;
                    _step = 999;
                    break;
                }

                DebugElement = Elements[_el];
                ModLog.Info($"Visual self-test: tick procs for {Names[_el]} ({Elements[_el]}).");
                WoundSystem.DebugClearWounds();
                WoundSystem.DebugWoundNearest(now, 1, direct: true); // 0.9.23: as a bolt's hit: its 2 split cogs too
                _el++;
                _waitUntil = real + 3.5f;
                break;

            // ---- Last Grain
            case 0:
                Frames.Clear();
                _recording = true;
                Next(real, 3f);
                break;
            case 1:
                LogFrames("baseline (3 s, no bubble)");
                Frames.Clear();
                // 0.9.4: one enemy corrupted BEFORE the slow (its gold rim must never appear: corruption wins)
                ModLog.Info($"Visual self-test: corrupted before Last Grain: {WoundSystem.DebugCorrupt(2, wounded: false)}.");
                LastGrainSystem.DebugRequest = true;
                StartProjectileCheck();
                Next(real, 0.1f);
                break;
            // 0.9.3: the Last Grain shots go by the bubble's own (game) time: the 0.8.5/0.9.2 runs shot them during a
            // level-up pause, when real time ran on and the bubble didn't
            case 2:
                if (GrainAge(now) >= 0.1f || real > _waitUntil + 12f)
                {
                    Shot("lastgrain_0.1s");
                    Next(real, 0f);
                }

                break;
            case 3: // a wounded pack inside the bubble: the cogs and the slowed enemies' gold rim together
                // 0.9.20: the start beat (the border's 0.3 s gold flash from its arrival at 0.3 s)
                if (!_beatShot && GrainAge(now) >= 0.42f)
                {
                    _beatShot = true;
                    Shot("lastgrain_start_beat_0.42s");
                }

                if (GrainAge(now) >= 0.6f || real > _waitUntil + 12f)
                {
                    WoundSystem.DebugWoundNearest(now, 4);
                    _step = 30;
                }

                break;
            case 30:
                if (GrainAge(now) >= 1.5f || real > _waitUntil + 12f)
                {
                    Shot("lastgrain_wounded_pack_rim");
                    // 0.9.23 (Stefan: the gold rim was "almost blinding" on the splitting worm): close-ups of a rimmed
                    // worm if one is slowed, and of any rimmed enemy
                    var worm = GoldRim.Sample("Worm");
                    if (worm.HasValue) DebugCapture.CloseUp(_dir, $"lastgrain_rim_close_{worm.Value.Name.Replace("(Clone)", "")}", worm.Value.Pos, 1.3f);
                    var anyRim = GoldRim.Sample("#none#");
                    if (anyRim.HasValue) DebugCapture.CloseUp(_dir, "lastgrain_rim_close_any", anyRim.Value.Pos, 1.3f);
                    ModLog.Info($"Visual self-test: gold rim close-ups: {(worm.HasValue ? worm.Value.Name : "no rimmed enemy")}.");
                    ModLog.Info($"Visual self-test: Last Grain at 1.5 s: {WoundSystem.Count} wound(s), gold rim on {GoldRim.Count} enemies, biggest slowed enemy {LastGrainSystem.BiggestSlowed()}.");
                    _step = 33;
                }

                break;
            case 33: // 0.9.4: corrupt a wounded, gold-rimmed enemy DURING the slow: the game's purple must take over
                ModLog.Info($"Visual self-test: corrupted during Last Grain: {WoundSystem.DebugCorrupt(0, wounded: true)} (rims {GoldRim.Count}).");
                _step = 34;
                _waitUntil = real + 0.35f;
                break;
            case 34:
                Shot("lastgrain_corrupted_slowed");
                ModLog.Info($"Visual self-test: corruption vs gold rim: skipped at the start {GoldRim.SkippedCorrupted}, handed back while lit {GoldRim.HandedBack}, rims now {GoldRim.Count}.");
                _step = 31;
                break;
            case 31:
                if (GrainAge(now) >= 2.0f || real > _waitUntil + 12f)
                {
                    Shot("lastgrain_2.0s");
                    _closedAt = -1f;
                    _shotEnd = false;
                    Next(real, 0f);
                }

                break;
            case 32: // the end: just before the close, then the ring flash just after it
            {
                var st = LastGrainSystem.LocalState;
                bool active = st != null && st.State == SpellBrigadeHourglassMage.Core.GrainState.Active;
                if (active && !_shotEnd && st!.ActiveRemaining(now) < 0.3f)
                {
                    Shot("lastgrain_end");
                    _shotEnd = true;
                }

                if (!active && _closedAt < 0f) _closedAt = real;
                if (_closedAt >= 0f && real - _closedAt >= 0.08f)
                {
                    EndProjectileCheck();
                    Shot("lastgrain_end_flash");
                    _step = 4;
                    _waitUntil = real + 2.5f;
                }

                break;
            }
            case 4: Next(real, 0f); break;
            case 5:
                LogFrames("Last Grain (capture frames left out)");
                _recording = false;
                _el = 0;
                Next(real, 0f);
                if (ModConfig.SelfTestScope.Value == SelfTestScopeMode.LastGrainOnly)
                {
                    ModLog.Info("Visual self-test: scope LastGrainOnly: Last Grain done.");
                    _step = 999; // -> done, quit
                }

                break;

            // ---- per element: the cog in flight, stuck cogs (Default: 0 / 50 / full and the pop)
            case 6:
                DebugElement = Elements[_el];
                DebugFill = null;
                _deadline = real + 6f;
                Next(real, 0f);
                break;
            case 7:
                if (ProjectileLook.BoltInFlight(0.14f, 0.3f) || real > _deadline)
                {
                    Shot($"bolt_{Names[_el]}");
                    Next(real, 0.1f);
                }

                break;
            case 8:
                WoundSystem.DebugWoundNearest(now, 3);
                ShowVanillaGlow(Elements[_el]);
                DebugFill = 0f;
                Next(real, 0.4f);
                break;
            case 9:
                if (_el == 0)
                {
                    Shot("wound_Default_0");
                    DebugFill = 1f;
                    _step = 10;
                    _waitUntil = real + 0.6f;
                    break;
                }

                DebugFill = 0.5f;
                _step = 11;
                _waitUntil = real + 0.5f;
                break;
            case 10: Shot("wound_Default_full"); DebugFill = 0.5f; Next(real, 0.5f); break;
            case 11:
                Shot($"wound_{Names[_el]}_50");
                LogCombo(Elements[_el], Names[_el]);
                DebugFill = null;
                _mark = WoundSystem.LastPopAt;
                _deadline = real + (_el >= FirstCombo ? 0.3f : 6f);
                Next(real, 0f);
                break;
            case 12: // the pop (Default), the ricochet (Lightning), a burning wound (Fire)
                if (Names[_el] == "Lightning" && !_shotRicochet && LastRicochetAt > _t0 && Time.time - LastRicochetAt < 0.25f)
                {
                    Shot("lightning_ricochet");
                    _shotRicochet = true;
                }

                if (Names[_el] == "Fire" && !_shotFire && real > _deadline - 5f)
                {
                    Shot("fire_burning");
                    _shotFire = true;
                }

                if (WoundSystem.LastPopAt > _mark && Time.time - WoundSystem.LastPopAt < 0.3f)
                {
                    if (Time.time - WoundSystem.LastPopAt < 0.04f) break; // the white-hot flash peaks just after the pop
                    if (_el == 0 || Names[_el] == "Fire" || Names[_el] == "Dark") Shot($"pop_{Names[_el]}");
                    Next(real, 1.2f);
                }
                else if (real > _deadline) Next(real, 0f);

                break;
            case 13:
                if (_ref != null) UnityEngine.Object.Destroy(_ref);
                _el++;
                _step = _el < Elements.Length ? 6 : 14;
                break;
            case 14: // the clutter check: a pack of 5 wounds at 0 / 30 / 60 / 90 / 100 %
                DebugElement = null;
                WoundSystem.DebugWoundNearest(now, 5);
                WoundSystem.DebugVaryTicks();
                Next(real, 0.6f);
                break;
            case 15:
                Shot("pack_mixed_fills");
                Next(real, 0.55f);
                break;
            case 16: // the damage-over-time numbers on the wounded pack (DotMode)
                Shot("dot_numbers");
                ModLog.Info($"Visual self-test: dot numbers shot ({SpellConfig.DotMode.Value}, {SpellConfig.DotFraction.Value:0.##} x cog every {SpellConfig.DotInterval.Value:0.##} s).");
                Next(real, 3.5f);
                _step = 20;
                break;

            // ---- the red upgrades
            case 20: // Overkill: kill a wounded enemy, the cog jumps
                DebugElement = null;
                WoundUpgrades.Grant(-1);
                WoundUpgrades.Grant(WoundVariants.Overkill); // the Ctrl+1 hotkey's own call
                StartBannerCheck();
                WoundSystem.DebugWoundNearest(now, 2);
                Next(real, 0.6f);
                break;
            case 21:
                _mark = LastOverkillAt;
                ModLog.Info($"Visual self-test: Overkill: killed {WoundSystem.DebugKillWounded()}.");
                Next(real, 0.25f);
                break;
            case 22:
                Shot("overkill_jump");
                ModLog.Info($"Visual self-test: Overkill: jumped = {LastOverkillAt > _mark}; {WoundSystem.Count} wound(s).");
                Next(real, 4f);
                break;
            case 23: // Chain: one wound, its pop bounces twice
                if (TestKitBlocks(out var why))
                {
                    ModLog.Info($"Visual self-test: Chain and Haste skipped: {why} (their pops can't land in the test's windows).");
                    _step = 27;
                    break;
                }

                WoundUpgrades.Grant(-1);
                WoundUpgrades.Grant(WoundVariants.Chain);
                WoundSystem.DebugWoundNearest(now, 1);
                _mark = Time.time;
                _deadline = real + 14f;
                Next(real, 0f);
                break;
            case 24:
                if (LastBounceAt > _mark && Time.time - LastBounceAt < 0.3f)
                {
                    Shot($"chain_depth{LastBounceDepth}");
                    _mark = LastBounceAt;
                    if (LastBounceDepth >= 2) Next(real, 3.5f);
                }
                else if (real > _deadline) Next(real, 0f);

                break;
            case 25: // Haste (solo): a pop hastes Horatio
                WoundUpgrades.Grant(-1);
                WoundUpgrades.Grant(WoundVariants.Haste);
                WoundSystem.DebugWoundNearest(now, 1);
                _deadline = real + 6f;
                Next(real, 0f);
                break;
            case 26:
                if (WoundUpgrades.Hasted.Count > 0)
                {
                    Shot("haste_horatio");
                    Next(real, 0.5f);
                }
                else if (real > _deadline)
                {
                    Shot("haste_timeout");
                    Next(real, 0f);
                }

                break;
            case 27:
                VariantDetailsGuard.Check();
                WoundUpgrades.Grant(-1);
                Next(real, 0.5f);
                break;
            default:
                _done = true;
                DebugElement = null;
                DebugFill = null;
                ModConfig.VisualSelfTest.Value = false;
                ModLog.Step($"Visual self-test: done after {real - _t0:0} s; Debug.VisualSelfTest switched back off; quitting.");
                SelfTestAutoRun.RestoreAndQuit();
                break;
        }
    }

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

    /// <summary>One line per element: its colours, the game's effect class, the Lightning ricochet and Dark corruption.</summary>
    private static void LogCombo(int v, string name)
    {
        var look = ElementColorsGame.For((ElementType)v);
        var split = ElementLook.Split(v);
        bool lightning = split is { } s1 && (s1.First == ElementLook.Lightning || s1.Second == ElementLook.Lightning);
        bool dark = split is { } s2 && (s2.First == ElementLook.Dark || s2.Second == ElementLook.Dark);
        string effect = v == 0 ? "none" : v > 100 ? "the Elements mod's (Execute patch)" : $"{(ElementType)v}Effect";
        ModLog.Info($"Visual self-test: element {name} ({v}): field {look.Base}, swirl {look.Swirl1.Normalized()}, sparks {look.Spark.Normalized()}, " +
                    $"halo {look.Base}, trail {(split != null || v == 0 ? "vanilla Sawblade " + name : "Sawblade Default tinted " + look.Name)}; " +
                    $"effect on cog hit / dot / pop: {effect}; per-tick ricochet {(lightning ? "yes" : "no")}; " +
                    $"Dark corruption recording {(dark ? (SpellConfig.DarkRecordsCorruptedDamage.Value ? "yes" : "yes when the toggle is on") : "n/a")}.");
    }

    /// <summary>Seconds (game time) since the local Last Grain opened; 0 when it isn't open.</summary>
    private static float GrainAge(float now)
    {
        var st = LastGrainSystem.LocalState;
        return st != null && st.State == SpellBrigadeHourglassMage.Core.GrainState.Active ? now - st.StateStart : 0f;
    }

    /// <summary>
    /// The Test Kit mod (if loaded) with its horde at more than 1x health or its enemies' health raised: nothing dies, the
    /// nearest enemies keep their wounds, and the Chain and Haste steps time out. Read from its config file (read only).
    /// </summary>
    private static bool TestKitBlocks(out string why)
    {
        why = "";
        try
        {
            bool loaded = false;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                if (a.GetName().Name == "SpellBrigadeTestKit")
                    loaded = true;
            var path = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "com.stefanws0.spellbrigadetestkit.cfg");
            if (!loaded || !System.IO.File.Exists(path)) return false;
            string section = "";
            bool enabled = true, horde = false;
            float hordeHp = 1f, enemyHp = 1f;
            foreach (var raw in System.IO.File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.StartsWith("[")) section = line;
                if (line.StartsWith("#") || !line.Contains("=")) continue;
                var kv = line.Split('=', 2);
                string k = kv[0].Trim(), v = kv[1].Trim();
                if (section == "[General]" && k == "Enabled") enabled = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                if (section == "[Horde]" && k == "Enabled") horde = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                if (section == "[Horde]" && k == "HealthMultiplier") float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hordeHp);
                if (section == "[Enemies]" && k == "HealthMultiplier") float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out enemyHp);
            }

            if (!enabled) return false;
            if (horde && hordeHp > 1.01f || enemyHp > 1.01f)
            {
                why = FormattableString.Invariant($"the Test Kit is on (horde {(horde ? "on" : "off")} at {hordeHp:0.#}x health, enemies at {enemyHp:0.#}x)");
                return true;
            }
        }
        catch (Exception ex)
        {
            ModLog.Info($"Visual self-test: couldn't read the Test Kit's settings ({ex.Message}).");
        }

        return false;
    }

    private static LevelUpEffectsTrigger? _levelUp;
    private static float _levelUpLook;

    /// <summary>The level-up effect is playing (found once, looked for again every 3 s until found).</summary>
    /// <summary>
    /// 0.9.17: the open store's choice made through the game's own path: the first card that isn't a red spell variant
    /// (StoreCard.ConfirmChoice, what clicking it does), else the game's own forced choice (StorePanel.ForceChoice, its
    /// multiplayer timeout). The run stays deterministic enough for the shots.
    /// </summary>
    private static float _storeSince = -1f, _nextStorePick;

    /// <summary>
    /// 0.9.18 (a round sat 6 minutes on a shop that opened before Horatio had spawned, so the test hadn't started and
    /// never picked): ticked from the runner in every scene while the self-test is armed, any scope. When the game's
    /// store panel has been open for 2 s, it picks the first card that isn't a red variant the click way
    /// (StoreCard.ConfirmChoice), else StoreManager.ChooseShopItem with the first non-red item, and looks again every
    /// 3 s (stores can queue up).
    /// </summary>
    /// <summary>0.9.21: true once the self-test has started in a run.</summary>
    public static bool Started => _started;

    private static Vector3 LocalPlayerPos()
    {
        var mgr = GameplayPlayerManager.Instance;
        if (mgr?.AlivePlayers != null)
            foreach (var p in mgr.AlivePlayers)
                if (p != null && p.IsOwner)
                    return p.transform.position;
        return Vector3.zero;
    }

    /// <summary>0.9.23 matrix: every enemy despawned (host), wounds cleared; the horde refills it.</summary>
    /// <summary>0.9.23: the local player's equipped spells; true when there is one at most.</summary>
    private static bool OneAttackOnly(out string list)
    {
        list = "?";
        try
        {
            var mgr = GameplayPlayerManager.Instance;
            GameplayPlayerIdentity? me = null;
            if (mgr?.Identities != null)
                foreach (var i in mgr.Identities)
                    if (i != null && i.IsOwner)
                        me = i;
            var spells = me?.stats?.GetEquippedSpells();
            if (spells == null) return true;
            var names = new List<string>();
            foreach (var s in spells) names.Add(s.ToString());
            list = names.Count == 0 ? "none" : string.Join(", ", names);
            return names.Count <= 1;
        }
        catch (Exception ex)
        {
            list = $"unreadable ({ex.Message})";
            return true;
        }
    }

    private static bool IsBossEnemy(Enemy e)
    {
        try
        {
            var h = e.hitbox != null ? e.hitbox.HealthContainer?.TryCast<EnemyHealthContainer>() : null;
            return h != null && h.IsBoss;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool BossAlive(out string name)
    {
        name = "";
        var all = Enemy.AllEnemies;
        if (all == null) return false;
        foreach (var e in all)
        {
            if (e == null || !e.gameObject.activeInHierarchy) continue;
            bool boss = IsBossEnemy(e) || e.gameObject.name.Contains("Elite");
            if (!boss) continue;
            name = e.gameObject.name;
            return true;
        }

        return false;
    }

    private static int ClearEnemies()
    {
        int n = 0;
        try
        {
            WoundSystem.DebugClearWounds();
            var all = Enemy.AllEnemies;
            if (all == null || !IsServer()) return 0;
            var list = new List<Enemy>();
            foreach (var e in all)
                if (e != null && e.gameObject.activeInHierarchy)
                    list.Add(e);
            foreach (var e in list)
            {
                // 0.9.23: never an objective's enemy (a hunt target): despawning it broke HuntTargetObjective.EndObjective,
                // which then threw "ArgumentNullException: obj" every frame
                if (e.GetComponentInParent<HuntTarget>() != null || e.GetComponentInChildren<HuntTarget>() != null) continue;
                // 0.9.23 (Stefan: our clear despawned the boss): never a boss
                if (IsBossEnemy(e)) continue;
                var no = e.NetworkObject;
                if (no != null && no.IsSpawned)
                {
                    no.Despawn(true);
                    n++;
                }
            }
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("st-clear", $"Visual self-test: matrix: couldn't clear the enemies ({ex.Message}).");
        }

        return n;
    }

    private static bool _matrixControl, _matrixControlDone;
    private static int _burstShot, _longShot, _iconEl, _iconShots, _lgRound, _lgShots;
    private static bool _godWas;
    private static readonly int[] IconElements = { 1, 10, 5 }; // 0.9.29 icon captures: Fire, Ice, Fire+Lightning
    private static readonly Queue<string> PendingShots = new();
    private static float _nextLongShot;
    private static float _soakEnd;
    private static int _matrixPass;

    /// <summary>The Test Kit's name for an element ("Fire", "Fire+Ice", "Earth+Dark"; doubles "Fire+Fire").</summary>
    /// <summary>
    /// 0.9.29: the Test Kit's god mode (its ModConfig.GodMode entry) set in memory only, with its file's save-on-set off
    /// while it changes, so the Test Kit's config file is never written. Returns the value it had.
    /// </summary>
    private static bool KitGod(bool on)
    {
        try
        {
            var t = Type.GetType("SpellBrigadeTestKit.ModConfig, SpellBrigadeTestKit");
            var entry = t?.GetField("GodMode")?.GetValue(null) as BepInEx.Configuration.ConfigEntry<bool>;
            if (entry == null)
            {
                ModLog.Info("Visual self-test: Test Kit god mode not found; left as it is.");
                return false;
            }

            bool was = entry.Value;
            if (was == on) return was;
            var file = entry.ConfigFile;
            bool save = file.SaveOnConfigSet;
            file.SaveOnConfigSet = false;
            try
            {
                entry.Value = on;
            }
            finally
            {
                file.SaveOnConfigSet = save;
            }

            ModLog.Info($"Visual self-test: Test Kit god mode {(on ? "on" : "off")} (in memory, file untouched).");
            return was;
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Visual self-test: Test Kit god mode switch failed ({ex.Message}).");
            return false;
        }
    }

    private static string KitName(int v)
    {
        string N(int e) => e switch { 1 => "Fire", 3 => "Lightning", 6 => "Acid", 10 => "Ice", 15 => "Dark", 101 => "Earth", 103 => "Air", _ => "None" };
        if (v == 0) return "None";
        if (v is 1 or 3 or 6 or 10 or 15 or 101 or 103) return N(v);
        if (v == 102) return "Earth+Earth";
        if (v == 104) return "Air+Air";
        if (ModPairs.Halves(v) is { } mp) return N(mp.First) + "+" + N(mp.Second);
        if (ElementLook.Split(v) is { } sp) return N(sp.First) + "+" + N(sp.Second);
        return "None";
    }

    /// <summary>0.9.23: SpellBrigadeTestKit.SelfTestApi.HoldBoss/HoldElites(bool) by reflection (Test Kit 0.3.22+).</summary>
    public static void KitHold(bool on)
    {
        try
        {
            var t = Type.GetType("SpellBrigadeTestKit.SelfTestApi, SpellBrigadeTestKit");
            var b = t?.GetMethod("HoldBoss", new[] { typeof(bool) });
            var e = t?.GetMethod("HoldElites", new[] { typeof(bool) });
            b?.Invoke(null, new object[] { on });
            e?.Invoke(null, new object[] { on });
            ModLog.Info($"Visual self-test: matrix: Test Kit boss/elite hold {(on ? "on" : "off")} ({(b != null && e != null ? "done" : "not available: needs Test Kit 0.3.22")}).");
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("st-kithold", $"Visual self-test: matrix: Test Kit hold failed ({ex.InnerException?.Message ?? ex.Message}).");
        }
    }

    private static bool _variantsGranted;

    /// <summary>0.9.27: SpellBrigadeTestKit.SelfTestApi.ListVariants(0) by reflection (Test Kit 0.3.24+): the starting attack's reds, logged.</summary>
    private static void KitListVariants()
    {
        try
        {
            var t = Type.GetType("SpellBrigadeTestKit.SelfTestApi, SpellBrigadeTestKit");
            var m = t?.GetMethod("ListVariants", new[] { typeof(int) });
            if (m == null)
            {
                ModLog.Info("Visual self-test: Variants list: not available (needs Test Kit 0.3.24).");
                return;
            }

            var list = m.Invoke(null, new object[] { 0 }) as System.Collections.IEnumerable;
            var names = new List<string>();
            if (list != null) foreach (var o in list) names.Add(o?.ToString() ?? "?");
            ModLog.Info($"Visual self-test: Variants list for {StartSpellName()} slot 0 ({names.Count}): {(names.Count > 0 ? string.Join(" | ", names) : "EMPTY")}.");
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("st-kitlistvar", $"Visual self-test: Test Kit ListVariants failed ({ex.InnerException?.Message ?? ex.Message}).");
        }
    }

    /// <summary>0.9.27: SelfTestApi.GrantVariant(0, name, count) for each 'Name=count' in Debug.SelfTestVariants; logs what was granted.</summary>
    private static int _controlsDone, _variantStage;

    /// <summary>
    /// 0.9.27: SelfTestApi.GrantVariant(0, name, count) for 'Name=count|Name=count'. 0.9.29: stages split by '>'; with a
    /// leading '~' one stage is granted per call (after every 2nd control window), without it all at once at the start.
    /// </summary>
    private static void KitGrantVariants()
    {
        _variantsGranted = true;
        var all = ModConfig.SelfTestVariants.Value.Trim();
        bool staged = all.StartsWith("~");
        var stages = all.TrimStart('~').Split('>', StringSplitOptions.RemoveEmptyEntries);
        string spec;
        if (staged)
        {
            if (_variantStage >= stages.Length) return;
            spec = stages[_variantStage++];
            ModLog.Info($"Visual self-test: Variants stage {_variantStage} of {stages.Length} ('{spec}') at run time {Time.timeSinceLevelLoad:0} s.");
        }
        else spec = string.Join("|", stages);

        if (spec.Length == 0) return;
        try
        {
            var t = Type.GetType("SpellBrigadeTestKit.SelfTestApi, SpellBrigadeTestKit");
            var m = t?.GetMethod("GrantVariant", new[] { typeof(int), typeof(string), typeof(int) });
            if (m == null)
            {
                ModLog.Warn("Visual self-test: Variants: GrantVariant not available (needs Test Kit 0.3.24); measuring without reds.");
                return;
            }

            foreach (var part in spec.Split('|', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split('=');
                string name = kv[0].Trim();
                int count = kv.Length > 1 && int.TryParse(kv[1].Trim(), out var c) ? c : 1;
                var got = m.Invoke(null, new object[] { 0, name, count });
                ModLog.Info($"Visual self-test: Variants: {StartSpellName()} slot 1 got {name} x{got} (asked {count}) at run time {Time.timeSinceLevelLoad:0} s.");
            }
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Visual self-test: Variants: GrantVariant failed ({ex.InnerException?.Message ?? ex.Message}).");
        }
    }

    private static string StartSpellName()
    {
        OneAttackOnly(out var s);
        return s;
    }

    private static System.Reflection.MethodInfo? _kitForce;
    private static bool _kitLooked;

    /// <summary>0.9.23: SpellBrigadeTestKit.SelfTestApi.ForceElement(0, combo) by reflection; logs what it returned.</summary>
    /// <summary>0.9.29: a capture with the UI on it (the back buffer at the end of the frame; ScreenCapture is stripped).</summary>
    private static void IconShot(string tag) => SpellBrigadeHourglassMage.Game.DebugCapture.ShootUi(_dir, tag);

    private static void KitForce(string combo)
    {
        try
        {
            if (!_kitLooked)
            {
                _kitLooked = true;
                var t = Type.GetType("SpellBrigadeTestKit.SelfTestApi, SpellBrigadeTestKit");
                _kitForce = t?.GetMethod("ForceElement", new[] { typeof(int), typeof(string) });
                ModLog.Info($"Visual self-test: matrix: Test Kit SelfTestApi.ForceElement {(_kitForce != null ? "found" : "not found (needs Test Kit 0.3.19)")}.");
            }

            if (_kitForce == null) return;
            var r = _kitForce.Invoke(null, new object[] { 0, combo });
            ModLog.Info($"Visual self-test: matrix: Test Kit forced '{combo}' -> {(r ?? "null")}.");
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("st-kitforce", $"Visual self-test: matrix: Test Kit ForceElement failed ({ex.InnerException?.Message ?? ex.Message}).");
        }
    }

    private static bool MatrixSkips(int el)
    {
        var list = ModConfig.SelfTestMatrixElements.Value;
        if (string.IsNullOrWhiteSpace(list) || el < 0 || el >= Elements.Length) return false;
        foreach (var part in list.Split(','))
            if (int.TryParse(part.Trim(), out var v) && v == Elements[el])
                return false;
        return true;
    }
    private static float _bounceSeen = -10f, _structureBefore;
    private static HealthContainer? _structure;
    private static string _structureName = "";
    private static Enemy? _dummy;
    private static int _despawned, _loggedDummy;

    private static HealthContainer? HealthOf(Enemy e)
    {
        var hb = e.hitbox;
        return hb != null ? hb.HealthContainer : null;
    }

    /// <summary>0.9.22 balance (Debug.SelfTestSingleTarget): one enemy only, the nearest to the local player; the rest despawned.</summary>
    private static void KeepOneEnemy()
    {
        var all = Enemy.AllEnemies;
        if (all == null || !IsServer()) return;
        try
        {
            if (_dummy == null || _dummy.WasCollected || !_dummy.gameObject.activeInHierarchy || HealthOf(_dummy) is not { } dh || dh.CurrentHealth <= 0f)
            {
                var me = LocalPlayerPos();
                float best = float.MaxValue;
                _dummy = null;
                foreach (var e in all)
                {
                    if (e == null || !e.gameObject.activeInHierarchy) continue;
                    var h = HealthOf(e);
                    if (h == null || h.CurrentHealth <= 0f) continue;
                    float d = (e.transform.position - me).sqrMagnitude;
                    if (d < best)
                    {
                        best = d;
                        _dummy = e;
                    }
                }

                if (_dummy != null && _loggedDummy++ < 12) ModLog.Info($"Visual self-test: single target: '{_dummy.gameObject.name}' (the others despawned, {_despawned} so far).");
            }

            // 0.9.22: the dummy never dies (topped up below half health, on the host's synced health), so the damage log
            // measures damage into one enemy rather than the horde's spawn rate
            // and it stays 3 m from the player (a standing wizard's short-range attacks reach it; held, not walked)
            if (_dummy != null)
            {
                try
                {
                    var at = LocalPlayerPos() + new Vector3(3f, 0f, 0f);
                    var agent = _dummy.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Warp(at);
                    else _dummy.transform.position = at;
                }
                catch (Exception ex)
                {
                    ModLog.WarnOnce("st-dummy-move", $"Visual self-test: couldn't hold the single target near the player ({ex.Message}).");
                }
            }

            var hc = _dummy != null ? HealthOf(_dummy) : null;
            if (hc != null && hc.CurrentHealth < hc.MaxHealth * 0.5f)
            {
                try
                {
                    hc.SyncedCurrentHealth.Value = hc.MaxHealth;
                }
                catch (Exception ex)
                {
                    ModLog.WarnOnce("st-dummy-heal", $"Visual self-test: couldn't top up the single target ({ex.Message}).");
                }
            }

            var gone = new List<Enemy>();
            foreach (var e in all)
                if (e != null && _dummy != null && e.Pointer != _dummy.Pointer && e.gameObject.activeInHierarchy)
                    gone.Add(e);
            foreach (var e in gone)
            {
                var no = e.NetworkObject;
                if (no != null && no.IsSpawned)
                {
                    no.Despawn(true);
                    _despawned++;
                }
            }
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("st-single", $"Visual self-test: single target unavailable ({ex.Message}).");
        }
    }

    private static bool IsServer()
    {
        try
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            return nm != null && nm.IsServer;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>0.9.21 balance: one party level's worth of XP (what the Test Kit's Ctrl+Shift+L does).</summary>
    private static void AddLevel()
    {
        try
        {
            var party = NetworkSingleton<PartyLevelManager>.Instance;
            if (party == null) return;
            var st = party.GetState();
            float need = st.RequiredExperience - st.CurrentExperience;
            if (need <= 0f) need = st.RequiredExperience;
            party.TryAddExperience(need + 0.5f);
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("st-level", $"Visual self-test: couldn't add a level ({ex.Message}).");
        }
    }

    private static float _storeShotAt = -1f;

    public static void StoreWatch(float real)
    {
        if (_done || !ModConfig.VisualSelfTest.Value) return;
        StoreManager? sm = null;
        try { sm = NetworkSingleton<StoreManager>.Instance; } catch (Exception) { }
        bool open = sm != null && sm.IsShopPanelActive && !sm.IsExitingStore;
        if (!open)
        {
            _storeSince = -1f;
            return;
        }

        if (_storeSince < 0f) _storeSince = real;
        // 0.9.29: the icon captures: the open store, once its cards have come in, before it is picked
        if (PendingShots.Count > 0 && real - _storeSince >= 1.3f && _storeShotAt != _storeSince)
        {
            _storeShotAt = _storeSince;
            IconShot(PendingShots.Dequeue());
            _iconShots++;
        }

        if (real - _storeSince < 2f || real < _nextStorePick) return;
        _nextStorePick = real + 3f;
        string how = AutoPick();
        if (how.StartsWith("no store open") || how.StartsWith("couldn't"))
        {
            try
            {
                StoreItem? pick = null;
                foreach (var it in sm!.itemsCurrentlyInStore)
                    if (it != null && it.TryCast<SpellVariantItem>() == null)
                    {
                        pick = it;
                        break;
                    }

                pick ??= sm.itemsCurrentlyInStore.Count > 0 ? sm.itemsCurrentlyInStore[0] : null;
                if (pick != null)
                {
                    sm.ChooseShopItem(pick);
                    how += $"; chose '{pick.TitleEntry}' through StoreManager.ChooseShopItem";
                }
            }
            catch (Exception ex)
            {
                how += $"; ChooseShopItem failed ({ex.Message})";
            }
        }

        ModLog.Info($"Visual self-test: store open {real - _storeSince:0} s unattended: {how}.");
    }

    private static string AutoPick()
    {
        try
        {
            var panel = Singleton<StorePanel>.Instance;
            if (panel == null || !panel.isOpen) return "no store open (another pause)";
            if (panel.HasChosenCard) return "a card is already chosen";
            var cards = panel.activeImprovementCards;
            if (cards != null)
                foreach (var card in cards)
                {
                    var item = card != null ? card.storeItem : null;
                    if (item == null || item.TryCast<SpellVariantItem>() != null) continue;
                    card.ConfirmChoice();
                    return $"picked '{item.TitleEntry}' ({item.GetIl2CppType().Name})";
                }

            panel.ForceChoice();
            return "no plain card: the game's forced choice";
        }
        catch (Exception ex)
        {
            return $"couldn't pick ({ex.Message})";
        }
    }

    private static bool LevelUpShowing(float real)
    {
        try
        {
            if (_levelUp == null || _levelUp.WasCollected)
            {
                _levelUp = null;
                if (real < _levelUpLook) return false;
                _levelUpLook = real + 3f;
                foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<LevelUpEffectsTrigger>()))
                {
                    var t = o.TryCast<LevelUpEffectsTrigger>();
                    if (t != null && t.gameObject.scene.IsValid())
                    {
                        _levelUp = t;
                        break;
                    }
                }
            }

            var fx = _levelUp != null ? _levelUp.effect : null;
            return fx != null && fx.gameObject.activeInHierarchy && (fx.isPlaying && fx.particleCount > 0);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// The vanilla Sawblade and Orb (Magic Missile, Default) beside Horatio, their Visuals only (scripts stripped, nothing networked),
    /// for a side-by-side shot with the flying cog.
    /// </summary>
    /// <summary>
    /// 0.9.17: in a row in front of Horatio, 0.8 m up, lying flat: the element's vanilla Sawblade (its Visuals, spinning
    /// by its own animator), our thrown cog (the shared CogVisual at BoltSize, spinning, with its sparks) and our stuck
    /// cog (a real StuckCog, full). Ticked every frame by <see cref="TickLineup"/>.
    /// </summary>
    private static string ShowLineup(int element)
    {
        try
        {
            ClearLineup();
            var me = Horatios.LocalHoratio != null ? Horatios.LocalHoratio.currentGameplayPlayer : null;
            var cam = Camera.main;
            if (me == null || cam == null) return "no Horatio or camera";
            var right = cam.transform.right;
            right.y = 0f;
            right.Normalize();
            var toCam = -cam.transform.forward;
            toCam.y = 0f;
            toCam.Normalize();
            _lineCentre = me.transform.position + toCam * 2.6f + Vector3.up * 1.8f; // round 4: above the map's rocks
            _lineup = new GameObject("HourglassMage_SelfTestLineup");
            _lineup.transform.position = _lineCentre;
            var el = (ElementType)element;
            var look = ElementColorsGame.For(el);
            string done = "";

            // the vanilla Sawblade of this element
            var box = CharacterInfoDisplay.GetSpellData(SpellType.Sawblade)?.Configuration?.PrefabContainer;
            GameObject? prefab = null;
            try
            {
                prefab = box != null ? box.GetPrefab(el) : null;
            }
            catch (Exception)
            {
                // not a Sawblade element
            }

            prefab ??= box != null ? box.DefaultPrefab : null;
            if (prefab != null)
            {
                Transform? visuals = null;
                for (int i = 0; i < prefab.transform.childCount; i++)
                    if (prefab.transform.GetChild(i).name.StartsWith("Visual"))
                        visuals = prefab.transform.GetChild(i);
                var copy = UnityEngine.Object.Instantiate((visuals ?? prefab.transform).gameObject, _lineup.transform, false);
                _lineVanilla = copy;
                foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb != null)
                        UnityEngine.Object.Destroy(mb);
                copy.transform.position = _lineCentre - right * 2.5f;
                copy.SetActive(true);
                done += $"vanilla '{prefab.name}' left";
            }

            // our thrown cog
            _lineThrownHolder = new GameObject("Thrown").transform;
            _lineThrownHolder.SetParent(_lineup.transform, false);
            _lineThrownHolder.position = _lineCentre;
            _lineThrownHolder.localScale = Vector3.one * (SpellConfig.BoltSize.Value * SpellConfig.BoltVisualScale.Value / 2f);
            _lineThrown = new CogVisual(_lineThrownHolder, "Cog");
            _lineThrown.SetElement(el, look);
            var sparkAt = new GameObject("ThrownSparks").transform;
            sparkAt.SetParent(_lineup.transform, false);
            sparkAt.position = _lineCentre;
            _lineSparks = BoltTrail.CogSparks(sparkAt, el, look, SpellConfig.BoltSize.Value * SpellConfig.BoltVisualScale.Value / 2f);
            done += $", thrown ({_lineThrown.Describe()}) middle";

            // our stuck cog, full
            _lineStuckAt = _lineCentre + right * 1.9f;
            _lineStuck = StuckCog.Create(null, _lineStuckAt, el, look);
            done += _lineStuck != null ? ", stuck (full) right" : ", no stuck cog";
            return done;
        }
        catch (Exception ex)
        {
            return $"failed ({ex.Message})";
        }
    }

    private static void TickLineup()
    {
        if (_lineup == null) return;
        float now = Time.time;
        _lineSpin = (_lineSpin - SpellConfig.BoltSpin.Value * Time.deltaTime * SpinScale) % 360f; // as ProjectileLook: counter-clockwise
        if (_lineThrown != null && _lineThrownHolder != null)
        {
            _lineThrownHolder.rotation = Quaternion.Euler(90f, 0f, 0f);
            _lineThrown.Tick(0f, now, _lineSpin);
            BoltTrail.FollowSpin(_lineSparks, _lineThrown.Spin);
        }

        _lineStuck?.Update(1f, now, Time.deltaTime, _lineStuckAt);
    }

    private static void ClearLineup()
    {
        _lineThrown?.Destroy();
        _lineThrown = null;
        _lineStuck?.Vanish();
        _lineStuck = null;
        if (_lineup != null) UnityEngine.Object.Destroy(_lineup);
        _lineup = null;
    }

    private static string ShowVanillaPair()
    {
        try
        {
            if (_ref != null) UnityEngine.Object.Destroy(_ref);
            var me = Horatios.LocalHoratio != null ? Horatios.LocalHoratio.currentGameplayPlayer : null;
            if (me == null) return "no Horatio";
            _ref = new GameObject("HourglassMage_SelfTestVanillaPair");
            var at = me.transform.position;
            string done = "";
            foreach (var (type, side) in new[] { (SpellType.Sawblade, 1.6f), (SpellType.Orb, -1.6f) })
            {
                var prefab = CharacterInfoDisplay.GetSpellData(type)?.Configuration?.PrefabContainer?.DefaultPrefab;
                if (prefab == null) continue;
                Transform? visuals = null;
                for (int i = 0; i < prefab.transform.childCount; i++)
                    if (prefab.transform.GetChild(i).name.StartsWith("Visual"))
                        visuals = prefab.transform.GetChild(i);
                var copy = UnityEngine.Object.Instantiate((visuals ?? prefab.transform).gameObject, _ref.transform, false);
                foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb != null)
                        UnityEngine.Object.Destroy(mb);
                copy.transform.position = at + me.transform.right * side + Vector3.up * 1.2f;
                copy.SetActive(true);
                done += $"{type} '{prefab.name}'{(visuals != null ? "/" + visuals.name : "")} ";
            }

            return done.Length > 0 ? done.Trim() : "no vanilla prefabs reachable";
        }
        catch (Exception ex)
        {
            return $"failed ({ex.Message})";
        }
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
}
