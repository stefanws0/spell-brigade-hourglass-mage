namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Core;
using UnityEngine;

/// <summary>
/// 0.8.13 developer aid (Debug.SkinCaptureTour, off by default): walks the game through every Horatio skin and saves
/// screenshots into BepInEx\HourglassCaptures\tour, so the skins can be checked in the real game without anyone at the
/// keyboard. Start menu → Play solo; in the lobby, each skin in turn: the lobby model, then the select screen (the
/// skin's Select clip, then its MenuIdle); then a short solo run with one skin: standing, then running in a circle
/// (the move input is set the way the game's own tests do), then standing again. It puts the save's selected character
/// and skins back and quits the game. Gives up and quits after 8 minutes.
/// Value: "menus,1002" = lobby and select tour, then a run as skin 1002; "menus=1001,1003" = the lobby and select tour
/// for skin 1001 only, then a run as 1003; "1003" = only a run as skin 1003. "flip" (0.8.16) adds, at the start of the
/// run, the Flip held at six moments of the head's turn, each shot from the gameplay camera and from close by.
/// "wizards" (0.8.18) opens the Wizards panel the game's way with Horatio and his Pocket Watch picked and logs the
/// selection before and after (the panel's Open used to resolve him to Reginald); "close" (0.8.18) adds close-up shots
/// of the run, standing and moving. "unlocks" (0.8.20) keeps the skin locks on (every other tour opens all skins) and
/// shows the outfit menu at rank 1, rank 3, rank 6 and Prestige 1 (Horatio's live rank set for each, put back at the
/// end), each skin highlighted; "grain" (0.8.20) logs the run's spells and opens Last Grain in the run.
/// </summary>
internal static class SkinCaptureTour
{
    private enum Phase { Off, Menu, Lobby, Run, Done }

    private static Phase _phase = Phase.Menu;
    private static bool _parsed, _menus;
    private static int _menusOnly;
    private static bool _outfit, _flipShots, _wizards, _closeShots, _unlocks, _grain;
    private static int _origRank = -1, _origPrestige;
    private static int _runSkin;
    private static float _start = -1f, _seen = -1f, _nextTry, _nextLook;
    private static readonly List<(float at, Action act)> Steps = new();
    private static bool _stepsBuilt;
    private static CharacterId _origChar;
    private static SkinId _origSkin;
    private static bool _haveOrig;
    private static PlayerMotor? _motor;
    private static float _moveUntil = -1f, _moveFrom;
    private static float _lastReal = -1f, _pausedSince = -1f, _nextPick;

    public static void Tick(float real)
    {
        if (!Parse() || _phase == Phase.Done) return;
        if (_start < 0f) _start = real;
        if (real - _start > 480f) { Finish("timed out after 8 minutes"); return; }
        float step = _lastReal > 0f ? real - _lastReal : 0f;
        _lastReal = real;
        if (_runBuilt && Time.timeScale < 0.01f)
        {
            // a level-up store pauses the run: hold the shots and the walk, and pick a card the game's way after 1 s
            if (_pausedSince < 0f) _pausedSince = real;
            for (int i = 0; i < Steps.Count; i++) Steps[i] = (Steps[i].at + step, Steps[i].act);
            if (_moveUntil > 0f) { _moveUntil += step; _moveFrom += step; }
            if (real - _pausedSince > 1f && real >= _nextPick) { _nextPick = real + 3f; ModLog.Info($"Skin tour: run paused: {PickCard()}."); }
            return;
        }
        _pausedSince = -1f;
        if (_moveUntil > 0f) Steer(real);
        for (int i = 0; i < Steps.Count; i++)
        {
            if (real < Steps[i].at) continue;
            var act = Steps[i].act;
            Steps.RemoveAt(i--);
            try { act(); } catch (Exception ex) { ModLog.Info($"Skin tour: step failed: {ex.GetType().Name}: {ex.Message}"); }
        }
        if (Steps.Count > 0 || real < _nextLook) return;
        _nextLook = real + 0.5f;

        switch (_phase)
        {
            case Phase.Menu:
            {
                var menu = Find<StartMenuViewModel>();
                if (menu == null || !menu.isActiveAndEnabled) { if (Ready() != null) { _phase = Phase.Lobby; _seen = -1f; } return; }
                if (_seen < 0f) _seen = real;
                if (real - _seen < 4f || real < _nextTry) return;
                _nextTry = real + 15f;
                Shoot("menu");
                ModLog.Info("Skin tour: start menu: Play solo.");
                menu.PlaySolo?.Invoke();
                _phase = Phase.Lobby; _seen = -1f;
                return;
            }
            case Phase.Lobby:
            {
                var ready = Ready();
                if (ready == null || !ready.isActiveAndEnabled) { _seen = -1f; return; }
                if (_seen < 0f) _seen = real;
                if (real - _seen < 6f || _stepsBuilt) return;
                _stepsBuilt = true;
                BuildLobbySteps(real);
                return;
            }
            case Phase.Run:
            {
                var me = SpellBrigadeHourglassMage.Spell.Horatios.LocalAny;
                if (me == null) { _seen = -1f; return; }
                if (_seen < 0f) { _seen = real; ModLog.Info("Skin tour: in the run."); }
                if (real - _seen < 5f) return;
                if (_runBuilt) return;
                _runBuilt = true;
                BuildRunSteps(real, me);   // its last step finishes the tour
                return;
            }
        }
    }

    private static bool _runBuilt;

    /// <summary>0.8.20: the tour value asks for the skin locks to stay on ("unlocks"); read straight from the config.</summary>
    public static bool ControlsUnlocks
    {
        get
        {
            if (_controlsUnlocks is { } known) return known;
            bool on = false;
            foreach (var part in (ModConfig.SkinCaptureTour.Value ?? "").Split(','))
                if (part.Trim().Equals("unlocks", StringComparison.OrdinalIgnoreCase))
                    on = true;
            _controlsUnlocks = on; // 0.9.37: read once (the lock check asks often)
            return on;
        }
    }

    private static bool? _controlsUnlocks;

    private static bool Parse()
    {
        if (_parsed) return _phase != Phase.Off;
        _parsed = true;
        var v = (ModConfig.SkinCaptureTour.Value ?? "").Trim();
        if (v.Length == 0) { _phase = Phase.Off; return false; }
        foreach (var part in v.Split(','))
        {
            var p = part.Trim();
            if (p.Equals("menus", StringComparison.OrdinalIgnoreCase)) _menus = true;
            else if (p.Equals("outfit", StringComparison.OrdinalIgnoreCase)) _outfit = true;
            else if (p.Equals("flip", StringComparison.OrdinalIgnoreCase)) _flipShots = true;
            else if (p.Equals("wizards", StringComparison.OrdinalIgnoreCase)) _wizards = true;
            else if (p.Equals("close", StringComparison.OrdinalIgnoreCase)) _closeShots = true;
            else if (p.Equals("unlocks", StringComparison.OrdinalIgnoreCase)) _unlocks = true;
            else if (p.Equals("grain", StringComparison.OrdinalIgnoreCase)) _grain = true;
            else if (p.StartsWith("menus=", StringComparison.OrdinalIgnoreCase) && int.TryParse(p.Substring(6), out var only)) { _menus = true; _menusOnly = only; }
            else if (int.TryParse(p, out var id) && Skins.IsOurs(id)) _runSkin = id;
        }
        if (_runSkin == 0) _runSkin = Ids.SkinId;
        ModLog.Info($"Skin tour on: {(_menus ? "lobby and select screen for every skin, then " : "")}a run as skin {_runSkin}.");
        return true;
    }

    private static void BuildLobbySteps(float t)
    {
        var lp = SingletonPersistent<LocalPlayer>.Instance;
        if (lp != null && !_haveOrig)
        {
            _origChar = lp.selectedCharacter;
            LobbyPatches.EnsureEntries(lp);
            try { _origSkin = lp.selectedSkinPerCharacter[CharacterSetup.Id]; } catch { _origSkin = CharacterSetup.SkinIdValue; }
            _haveOrig = true;
            ModLog.Info($"Skin tour: the save had character {(int)_origChar}, Hourglass skin {(int)_origSkin}; both are put back at the end.");
        }
        // a tour quits in the middle of its run, so the next start greets with the "we recovered your gold" modal
        var modal = Find<RunProgressRecoveryModal>();
        if (modal != null && modal.isActiveAndEnabled)
        {
            modal.Hide();
            modal.gameObject.SetActive(false);   // Hide() alone left it on screen
            ModLog.Info($"Skin tour: closed the run recovery message ({modal.gameObject.name}).");
        }
        Steps.Add((t + 1f, () => Shoot("lobby_start")));
        t += 1.5f;
        if (_menus)
        {
            foreach (var s in Skins.All)
            {
                if (!CharacterSetup.IsOurSkin(s.SkinId) && s.SkinId != Ids.SkinId) continue;
                if (_menusOnly != 0 && s.SkinId != _menusOnly) continue;
                var skin = s; var key = s.Key;
                Steps.Add((t + 0.1f, () => Pick(skin.SkinId)));          // the lobby model plays its Select on the switch
                Steps.Add((t + 0.7f, () => Shoot($"lobby_{key}_sel_a")));
                Steps.Add((t + 1.4f, () => Shoot($"lobby_{key}_sel_b")));
                Steps.Add((t + 2.1f, () => Shoot($"lobby_{key}_sel_c")));
                Steps.Add((t + 4.5f, () => Shoot($"lobby_{key}_idle")));
                Steps.Add((t + 5f, () => OpenSelect(skin.SkinId)));
                Steps.Add((t + 5.7f, () => Shoot($"select_{key}_a")));
                Steps.Add((t + 6.5f, () => Shoot($"select_{key}_b")));
                Steps.Add((t + 7.1f, () => Shoot($"select_{key}_c")));   // 0.8.18: into the bow (Select 1.55-2.5 s)
                Steps.Add((t + 9.5f, () => Shoot($"select_{key}_idle")));
                Steps.Add((t + 10f, CloseSelect));
                t += 11f;
            }
        }
        if (_outfit) t = BuildOutfitSteps(t);
        if (_unlocks) t = BuildUnlockSteps(t);
        if (_wizards) t = BuildWizardsSteps(t);
        Steps.Add((t + 0.1f, () => Pick(_runSkin)));
        Steps.Add((t + 3f, () => Shoot($"lobby_run_{_runSkin}")));
        Steps.Add((t + 3.5f, () =>
        {
            ModLog.Info($"Skin tour: lobby: ready with skin {_runSkin}.");
            var mm = MainMenuManager.Instance;
            if (mm == null || !mm.IsLocalPlayerReady()) Ready()?.SetIsReady(true);
            _phase = Phase.Run; _seen = -1f;
        }));
    }

    /// <summary>
    /// The outfit (wardrobe) menu with Horatio selected: logs what the menu's own lookups return, opens it, clicks each
    /// of Horatio's skins the way a button does (OutfitSelector.SelectOutfit) and logs the selected wizard and skin
    /// after each; then the same look at Reginald's menu, and Horatio again.
    /// </summary>
    private static float BuildOutfitSteps(float t)
    {
        Steps.Add((t, () => OutfitProbe("start")));
        Steps.Add((t + 0.1f, () =>
        {
            var lp = SingletonPersistent<LocalPlayer>.Instance;
            lp!.SetSelectedCharacter(CharacterSetup.Id);
            OutfitProbe("after_SetSelectedCharacter");
            MainMenuManager.Instance?.SyncCharacter(CharacterSetup.Id, (SkinId)Ids.SkinId);
            OutfitProbe("after_SyncCharacter");
        }));
        Steps.Add((t + 2f, () => OutfitProbe("horatio_before_open")));
        Steps.Add((t + 2.2f, () => OpenOutfit(true)));
        Steps.Add((t + 3.5f, () => { OutfitProbe("horatio_open"); Shoot("outfit_horatio_open"); }));
        t += 4f;
        foreach (var s in Skins.All)
        {
            if (!CharacterSetup.IsOurSkin(s.SkinId) && s.SkinId != Ids.SkinId) continue;
            var id = s.SkinId; var key = s.Key;
            Steps.Add((t, () => ClickOutfit(id)));
            Steps.Add((t + 1.5f, () => { OutfitProbe($"after_click_{key}"); Shoot($"outfit_click_{key}"); }));
            t += 2.5f;
        }
        Steps.Add((t, () => OpenOutfit(false)));
        Steps.Add((t + 1f, () => { OutfitProbe("horatio_closed"); Shoot("outfit_closed"); }));
        // Reginald's own menu, unchanged?
        Steps.Add((t + 1.5f, () => PickVanilla(0)));
        Steps.Add((t + 3.5f, () => OpenOutfit(true)));
        Steps.Add((t + 5f, () => { OutfitProbe("reginald_open"); Shoot("outfit_reginald_open"); }));
        Steps.Add((t + 5.5f, () => OpenOutfit(false)));
        return t + 6.5f;
    }

    /// <summary>
    /// 0.8.18: Horatio with his Pocket Watch picked, then the Wizards panel opened the way its button does
    /// (CharacterPanel.Open, without the select tour's forced Display): the selection must still be Horatio and 1001
    /// afterwards (it was Reginald). Then the panel closed, and the same once more.
    /// </summary>
    private static float BuildWizardsSteps(float t)
    {
        Steps.Add((t, () => { Pick(Ids.PocketWatchSkinId); OutfitProbe("wizards_picked"); }));
        for (int round = 0; round < 2; round++)
        {
            int r = round;
            Steps.Add((t + 1.5f, () =>
            {
                var panel = Find<CharacterPanel>();
                if (panel == null) { ModLog.Info("Skin tour: no character panel in this scene."); return; }
                panel.Open();
                OutfitProbe($"wizards_open_{r}");
            }));
            Steps.Add((t + 3.5f, () => { OutfitProbe($"wizards_open_{r}_later"); Shoot($"wizards_open_{r}"); }));
            Steps.Add((t + 4f, CloseSelect));
            Steps.Add((t + 5.5f, () => { OutfitProbe($"wizards_closed_{r}"); Shoot($"wizards_closed_{r}"); }));
            t += 5.5f;
        }
        return t + 0.5f;
    }

    private static void OutfitProbe(string tag)
    {
        try
        {
            var lp = SingletonPersistent<LocalPlayer>.Instance;
            var sel = lp != null ? lp.GetSelectedCharacter() : (CharacterId)(-1);
            var skin = lp != null ? (int)lp.GetSelectedSkin() : -1;
            var res = CharacterResourceRepository.Get(sel);
            var list = OutfitSelector.GetCharacterSkins();
            var ids = new List<string>();
            if (list != null) foreach (var c in list) if (c != null) ids.Add(((int)c.SkinId).ToString());
            var buttons = new List<string>();
            var selector = Find<OutfitSelector>();
            if (selector != null)
                foreach (var b in selector.GetComponentsInChildren<OutfitButton>(true))
                    if (b != null && b.gameObject.activeInHierarchy && b.characterSkin != null) buttons.Add(((int)b.characterSkin.SkinId).ToString());
            int field = lp != null ? (int)lp.selectedCharacter : -1;
            string mapped = "none";
            try { if (lp != null && lp.selectedSkinPerCharacter != null && lp.selectedSkinPerCharacter.ContainsKey(CharacterSetup.Id)) mapped = ((int)lp.selectedSkinPerCharacter[CharacterSetup.Id]).ToString(); } catch { }
            ModLog.Info($"Skin tour: outfit {tag}: field selectedCharacter {field}, Horatio's skin entry {mapped}, same LocalPlayer as LocalPlayer.Instance {(lp != null && LocalPlayerInstanceSame(lp))}; selected character {(int)sel}, skin {skin}; Get(selected) -> {(res != null ? ((int)res.Id).ToString() : "null")}; " +
                        $"GetCharacterSkins -> [{string.Join(",", ids)}]; buttons shown [{string.Join(",", buttons)}]; panel open {Find<OutfitPanel>()?.isActiveAndEnabled}.");
        }
        catch (Exception ex)
        {
            ModLog.Info($"Skin tour: outfit {tag}: probe failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static bool LocalPlayerInstanceSame(LocalPlayer lp)
    {
        int n = 0; bool same = false;
        foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<LocalPlayer>()))
        {
            var l = o.TryCast<LocalPlayer>(); if (l == null) continue; n++;
            if (l.Pointer == lp.Pointer) same = true;
            else ModLog.Info($"Skin tour: another LocalPlayer object: '{l.name}', field selectedCharacter {(int)l.selectedCharacter}.");
        }
        return same && n == 1;
    }

    private static void OpenOutfit(bool open)
    {
        var panel = Find<OutfitPanel>();
        if (panel == null) { ModLog.Info("Skin tour: no outfit panel in this scene."); return; }
        if (open) panel.Open(); else panel.Close();
    }

    private static void ClickOutfit(int skin)
    {
        var selector = Find<OutfitSelector>();
        if (selector == null) { ModLog.Info("Skin tour: no outfit selector."); return; }
        var button = selector.GetOutfitButton((SkinId)skin);
        ModLog.Info($"Skin tour: outfit: clicking skin {skin} (button {(button != null ? "found" : "missing")}).");
        if (button == null) return;
        Find<OutfitPanel>()?.OnHighlightStarted((SkinId)skin);   // a real click hovers first: the preview follows the hover
        selector.SelectOutfit((SkinId)skin);
    }

    private static void PickVanilla(int character)
    {
        var lp = SingletonPersistent<LocalPlayer>.Instance;
        if (lp == null) return;
        lp.SetSelectedCharacter((CharacterId)character);
        MainMenuManager.Instance?.SyncCharacter((CharacterId)character, lp.GetSelectedSkin((CharacterId)character));
        ModLog.Info($"Skin tour: lobby: character {character}.");
    }

    private static void BuildRunSteps(float t, GameplayPlayerIdentity me)
    {
        string key = Skins.ById(_runSkin)?.Key ?? _runSkin.ToString();
        _motor = me.GetComponent<PlayerMotor>() ?? me.GetComponentInChildren<PlayerMotor>();
        if (_motor == null)
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<GameplayPlayer>()))
            {
                var gp = o.TryCast<GameplayPlayer>();
                if (gp != null && gp.IsOwner && gp.isActiveAndEnabled) { _motor = gp.PlayerMotor; break; }
            }
        ModLog.Info($"Skin tour: run as {key}; player motor {(_motor != null ? "found" : "missing")}.");
        if (_grain) Steps.Add((t, () => LogSpells(me)));
        Steps.Add((t, () => Shoot($"run_{key}_idle_a")));
        Steps.Add((t + 1.5f, () => Shoot($"run_{key}_idle_b")));
        if (_closeShots) Steps.Add((t + 1.8f, () => CloseShot(me, $"run_{key}_idle_close")));
        if (_flipShots) t = BuildFlipSteps(t + 2f, me, key) - 2f;
        Steps.Add((t + 2f, () => { _moveFrom = Time.realtimeSinceStartup; _moveUntil = _moveFrom + 7f; }));
        Steps.Add((t + 3.5f, () => Shoot($"run_{key}_move_a")));
        Steps.Add((t + 4.1f, () => Shoot($"run_{key}_move_b")));
        if (_closeShots) Steps.Add((t + 4.6f, () => CloseShot(me, $"run_{key}_move_close")));
        Steps.Add((t + 5.7f, () => Shoot($"run_{key}_move_c")));
        Steps.Add((t + 7.3f, () => Shoot($"run_{key}_move_d")));
        Steps.Add((t + 10.5f, () => Shoot($"run_{key}_stop")));
        if (_grain)
        {
            Steps.Add((t + 11f, () => { LastGrainSystem.DebugRequest = true; ModLog.Info("Skin tour: Last Grain requested."); }));
            Steps.Add((t + 12f, () => Shoot($"run_{key}_grain_a")));
            Steps.Add((t + 13.5f, () => Shoot($"run_{key}_grain_b")));
            if (_closeShots) Steps.Add((t + 14f, () => CloseShot(me, $"run_{key}_grain_close")));
            Steps.Add((t + 15f, () => { LogSpells(me); Shoot($"run_{key}_grain_c"); }));
            t += 4f;
        }
        Steps.Add((t + 12f, () => Finish("done")));
    }

    /// <summary>Flip frames 8-13 at 30 fps: the head's turn against the chest (90 deg at 9.5, 180 at 11).</summary>
    private static readonly int[] FlipFrames = { 8, 9, 10, 11, 12, 13 };

    private static float BuildFlipSteps(float t, GameplayPlayerIdentity me, string key)
    {
        foreach (var f in FlipFrames)
        {
            float at = f / 30f;
            Steps.Add((t, () =>
            {
                var anim = PlayerAnimator(me);
                anim?.HoldFlip(at);
                ModLog.Info($"Skin tour: Flip held at frame {f} ({(anim != null ? "on " + anim.gameObject.name : "no animator found")}).");
            }));
            Steps.Add((t + 0.2f, () => Shoot($"run_{key}_flip_{f:00}")));
            Steps.Add((t + 0.35f, () => CloseShot(me, $"run_{key}_flip_{f:00}_close")));
            t += 0.5f;
        }
        Steps.Add((t, () => PlayerAnimator(me)?.HoldFlip(-1f)));
        ModLog.Info($"Skin tour: {FlipFrames.Length} Flip frames held for shots.");
        return t + 0.5f;
    }

    /// <summary>Our model's animator on the local player: the identity object is not the player's root, so search
    /// from the player motor's root (found at the start of the run).</summary>
    private static HourglassAnimator? PlayerAnimator(GameplayPlayerIdentity me) =>
        OwnRig.FindAnimatorBelow(_motor != null ? _motor.transform.root : me.transform.root);

    /// <summary>The gameplay camera moved for one render to about 2.5 m in front of the head, then put back.</summary>
    private static void CloseShot(GameplayPlayerIdentity me, string tag)
    {
        var cam = Camera.main;
        if (cam == null) { Shoot(tag); return; }
        var tr = cam.transform;
        Vector3 p0 = tr.position; Quaternion r0 = tr.rotation;
        try
        {
            var body = PlayerAnimator(me)?.transform ?? me.transform;
            var head = body.position + Vector3.up * 1.2f;
            var back = p0 - head; back.y = 0f;
            var dir = (back.sqrMagnitude > 1e-4f ? back.normalized : Vector3.back) * 2.2f + Vector3.up * 1.0f;
            tr.position = head + dir;
            tr.rotation = Quaternion.LookRotation(head - tr.position, Vector3.up);
            Shoot(tag);
        }
        finally { tr.position = p0; tr.rotation = r0; }
    }

    /// <summary>Moves the player in a slow circle (about 7 s per turn), so the camera sees each side.</summary>
    private static void Steer(float real)
    {
        var dir = Vector2.zero;
        if (real < _moveUntil)
        {
            float a = (real - _moveFrom) * Mathf.PI * 2f / 7f;
            dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }
        else _moveUntil = -1f;
        try
        {
            if (_motor == null) return;
            _motor.SetCurrentMoveValueForTests(dir);
            _motor.mover?.OverrideMoveInput(dir);
        }
        catch (Exception ex)
        {
            ModLog.InfoOnce("tour-move", $"Skin tour: could not set the move input: {ex.Message}");
            _moveUntil = -1f;
        }
    }

    /// <summary>
    /// 0.8.20: the outfit menu at each unlock stage: Horatio's live rank and prestige set, the menu opened, every skin
    /// highlighted the way the mouse does it (the panel shows the lock line for a locked one), and a click on the
    /// Cuckoo at rank 1 must leave the selection alone. The stages end at Prestige 1, so a Cuckoo run can follow.
    /// </summary>
    private static float BuildUnlockSteps(float t)
    {
        Steps.Add((t, () =>
        {
            var (rank, prestige) = SkinLocks.Progress();
            _origRank = rank; _origPrestige = prestige;
            ModLog.Info($"Skin tour: unlocks: Horatio is rank {rank}, prestige {prestige}; put back at the end.");
            Pick(Ids.SkinId);
        }));
        t += 1.5f;
        foreach (var (rank, prestige, tag) in new[] { (1, 0, "rank1"), (3, 0, "rank3"), (6, 0, "rank6"), (1, 1, "prestige1") })
        {
            int r = rank, pr = prestige; string tg = tag;
            Steps.Add((t, () => SetProgress(r, pr, tg)));
            Steps.Add((t + 0.3f, () => OpenOutfit(true)));
            Steps.Add((t + 1.8f, () => { UnlockProbe(tg); DebugCapture.ShootUi("tour", $"unlock_{tg}_open"); }));
            t += 2.3f;
            foreach (var s in Skins.All)
            {
                if (!CharacterSetup.IsOurSkin(s.SkinId)) continue;
                var id = s.SkinId; var key = s.Key;
                Steps.Add((t, () => Find<OutfitPanel>()?.OnHighlightStarted((SkinId)id)));
                Steps.Add((t + 1.2f, () => DebugCapture.ShootUi("tour", $"unlock_{tg}_{key}")));
                t += 1.6f;
            }
            if (tg == "rank1" && CharacterSetup.IsOurSkin(Ids.CuckooSkinId))
            {
                Steps.Add((t, () => ClickOutfit(Ids.CuckooSkinId)));
                Steps.Add((t + 1f, () => { UnlockProbe("rank1_after_cuckoo_click"); DebugCapture.ShootUi("tour", "unlock_rank1_cuckoo_click"); }));
                t += 1.5f;
            }
            Steps.Add((t, () => OpenOutfit(false)));
            t += 1f;
        }
        return t;
    }

    private static void SetProgress(int rank, int prestige, string why)
    {
        var p = SingletonPersistent<LocalPlayer>.Instance?.GetCharacterRankManager()?.GetOrCreateProgressForCharacter(CharacterSetup.Id);
        if (p == null) { ModLog.Info("Skin tour: no rank progress for Horatio."); return; }
        p.CurrentRank = rank;
        p.Prestige = prestige;
        SkinLocks.Reset();
        ModLog.Info($"Skin tour: Horatio's rank {rank}, prestige {prestige} ({why}).");
    }

    private static void UnlockProbe(string tag)
    {
        var parts = new List<string>();
        foreach (var s in Skins.All)
        {
            var res = CharacterSetup.SkinResource(s.SkinId);
            parts.Add($"{s.SkinId} {(res == null ? "missing" : res.IsLockedByProgression() ? "locked" : "open")}");
        }
        var lp = SingletonPersistent<LocalPlayer>.Instance;
        int sel = lp != null ? (int)lp.GetSelectedSkin() : -1;
        ModLog.Info($"Skin tour: unlocks {tag}: {string.Join(", ", parts)}; selected skin {sel}.");
    }

    /// <summary>0.8.20: the local player's spells in the run, and whether Borrowed Time counts them as its Horatio.</summary>
    private static void LogSpells(GameplayPlayerIdentity me)
    {
        var names = new List<string>();
        try
        {
            var dict = me.stats?.attributeForSpells;
            if (dict != null) foreach (var kv in dict) names.Add(kv.Key.ToString());
        }
        catch (Exception ex) { names.Add("? " + ex.Message); }
        ModLog.Info($"Skin tour: run spells [{string.Join(", ", names)}]; skin {(me.SkinResource != null ? (int)me.SkinResource.SkinId : -1)}; " +
                    $"Borrowed Time holder {(SpellBrigadeHourglassMage.Spell.Horatios.LocalHoratio != null)}; Last Grain state {LastGrainSystem.LocalState?.State.ToString() ?? "none"}.");
    }

    private static void Pick(int skin)
    {
        var lp = SingletonPersistent<LocalPlayer>.Instance;
        if (lp == null) { ModLog.Info("Skin tour: no LocalPlayer."); return; }
        lp.SetSelectedCharacter(CharacterSetup.Id);
        LobbyPatches.EnsureEntries(lp);
        lp.selectedSkinPerCharacter[CharacterSetup.Id] = (SkinId)skin;
        MainMenuManager.Instance?.SyncCharacter(CharacterSetup.Id, (SkinId)skin);
        ModLog.Info($"Skin tour: lobby: Hourglass Mage, skin {skin}.");
    }

    private static void OpenSelect(int skin)
    {
        var panel = Find<CharacterPanel>();
        if (panel == null) { ModLog.Info("Skin tour: no character panel in this scene."); return; }
        panel.Open();
        panel.Display(CharacterSetup.Id, (SkinId)skin, false); // isLocked: true draws the black silhouette
        ModLog.Info($"Skin tour: select screen: skin {skin}.");
    }

    private static void CloseSelect()
    {
        Find<CharacterPanel>()?.Close();
    }

    private static void Finish(string why)
    {
        _moveUntil = -1f;
        try { _motor?.SetCurrentMoveValueForTests(Vector2.zero); _motor?.mover?.OverrideMoveInput(Vector2.zero); } catch { }
        try
        {
            var lp = SingletonPersistent<LocalPlayer>.Instance;
            if (lp != null && _haveOrig)
            {
                lp.selectedSkinPerCharacter[CharacterSetup.Id] = _origSkin;
                lp.SetSelectedCharacter(_origChar);
                ModLog.Info($"Skin tour: put back character {(int)_origChar}, Hourglass skin {(int)_origSkin}.");
            }
            if (_origRank >= 0) SetProgress(_origRank, _origPrestige, "put back");
        }
        catch (Exception ex) { ModLog.Info($"Skin tour: could not put the selection back: {ex.Message}"); }
        _phase = Phase.Done; Steps.Clear();
        ModLog.Info($"Skin tour: {why}; quitting the game.");
        Application.Quit();
    }

    /// <summary>The open level-up store's first plain card, confirmed the way clicking it does (else the game's own forced choice).</summary>
    private static string PickCard()
    {
        try
        {
            var panel = Singleton<StorePanel>.Instance;
            if (panel == null || !panel.isOpen) return "no store open";
            if (panel.HasChosenCard) return "a card is already chosen";
            var cards = panel.activeImprovementCards;
            if (cards != null)
                foreach (var card in cards)
                {
                    var item = card != null ? card.storeItem : null;
                    if (item == null || item.TryCast<SpellVariantItem>() != null) continue;
                    card.ConfirmChoice();
                    return $"picked '{item.TitleEntry}'";
                }
            panel.ForceChoice();
            return "the game's forced choice";
        }
        catch (Exception ex)
        {
            return $"couldn't pick ({ex.Message})";
        }
    }

    private static MainMenuReadyButton? Ready() => Find<MainMenuReadyButton>();

    private static void Shoot(string tag) => DebugCapture.Shoot(tag, "tour");

    private static T? Find<T>() where T : UnityEngine.Object
    {
        try
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<T>()))
            {
                var t = o.TryCast<T>();
                if (t != null) return t;
            }
        }
        catch (Exception)
        {
            // not in this scene
        }

        return null;
    }
}
