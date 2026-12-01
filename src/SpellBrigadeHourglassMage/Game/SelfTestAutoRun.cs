namespace SpellBrigadeHourglassMage.Game;

using System;
using UnityEngine;

/// <summary>
/// 0.9.17 developer aid (Debug.SelfTestAutoRun, only with Debug.VisualSelfTest on): walks the menus into a solo run
/// so the visual self-test can run without anyone at the keyboard, the way a player would: on the start menu it
/// invokes the menu's own "Play solo" action (<c>StartMenuViewModel.PlaySolo</c>, what the button calls), and in the
/// lobby it presses the ready button (<c>MainMenuReadyButton.SetIsReady(true)</c>) with the character the save already
/// has selected. Each step retries every 15 s and logs what it did; the self-test quits the game when it is done.
/// </summary>
internal static class SelfTestAutoRun
{
    private static float _menuSeen = -1f, _lobbySeen = -1f, _nextMenu, _nextLobby;
    private static bool _inRunLogged;
    private static float _nextLook, _nextDiag;

    private static float _quitAt = -1f;

    /// <summary>
    /// 0.9.22: puts the save's selection back, asks the game to save it (the selection only reached the save file when
    /// the game happened to save: 5 balance rounds in a row each found the last round's wizard), and quits 2 s later.
    /// </summary>
    public static void RestoreAndQuit()
    {
        if (ModConfig.SelfTestMatrix.Value) SpellBrigadeHourglassMage.Spell.VisualSelfTest.KitHold(false);
        RestoreCharacter();
        try
        {
            if (LocalEvents.OnUpgradeRefundsPerformed?.OnAction != null)
            {
                // the game's SaveOnUpgradePurchasedOrRefunded is this event's only listener (as the Arcane mod uses it)
                LocalEvents.OnUpgradeRefundsPerformed.Trigger(new UpgradeRefundsPerformedEventArgs());
                ModLog.Info("Self-test auto-run: asked the game to save the restored selection.");
            }
            else ModLog.Info("Self-test auto-run: no game save listener here; the selection is saved when the game next saves.");
        }
        catch (Exception ex)
        {
            ModLog.Info($"Self-test auto-run: couldn't ask the game to save ({ex.Message}).");
        }

        _quitAt = Time.realtimeSinceStartup + 2f;
    }

    public static void Tick(float real)
    {
        MaybeUndoAbstinence();
        if (_quitAt > 0f && real >= _quitAt)
        {
            _quitAt = -1f;
            Application.Quit();
            return;
        }

        if (!ModConfig.VisualSelfTest.Value || !ModConfig.SelfTestAutoRun.Value || real < _nextLook) return;
        _nextLook = real + (_outfitStep >= 0 && _outfitStep < 99 ? 0.25f : 1f); // the object search is slow: once a second
        if (SpellBrigadeHourglassMage.Spell.Horatios.LocalHoratio != null || SpellBrigadeHourglassMage.Spell.VisualSelfTest.Started)
        {
            if (!_inRunLogged)
            {
                _inRunLogged = true;
                var who = SpellBrigadeHourglassMage.Spell.Horatios.LocalHoratio?.currentGameplayPlayer;
                ModLog.Info($"Self-test auto-run: in a run as Horatio ('{(who != null ? who.gameObject.name : "?")}'); the self-test takes over.");
            }

            return;
        }

        // a run the self-test quit in the middle greets the next start with the "we recovered your gold" modal
        var modal = Find<RunProgressRecoveryModal>();
        if (modal != null && modal.isActiveAndEnabled)
        {
            modal.Hide();
            modal.gameObject.SetActive(false);
            ModLog.Info("Self-test auto-run: closed the run recovery message.");
        }

        var menu = Find<StartMenuViewModel>();
        if (real >= _nextDiag)
        {
            // 0.9.18: what it sees, every 15 s until the run (a round once sat 7 minutes with nothing logged)
            _nextDiag = real + 15f;
            string scene;
            try { scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name; } catch { scene = "?"; }
            var rb = Find<MainMenuReadyButton>();
            var lpd = SingletonPersistent<LocalPlayer>.Instance;
            string sel = lpd != null ? $"{(int)lpd.selectedCharacter}" : "?";
            string wiz = "none";
            try
            {
                foreach (var gp in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<GameplayPlayer>()))
                {
                    var g = gp.TryCast<GameplayPlayer>();
                    if (g != null && g.isActiveAndEnabled) wiz = g.gameObject.name;
                }
            }
            catch (Exception) { }
            ModLog.Info($"Self-test auto-run: scene '{scene}', start menu {(menu == null ? "none" : menu.isActiveAndEnabled ? "active" : "inactive")}, " +
                        $"ready button {(rb == null ? "none" : rb.isActiveAndEnabled ? "active" : "inactive")}, timeScale {Time.timeScale:0.##}, selected character {sel}, wizard '{wiz}'.");
        }

        if (menu != null && menu.isActiveAndEnabled)
        {
            if (_menuSeen < 0f) _menuSeen = real;
            if (real - _menuSeen > 4f && real >= _nextMenu)
            {
                _nextMenu = real + 15f;
                var play = menu.PlaySolo;
                if (play != null)
                {
                    ModLog.Info("Self-test auto-run: start menu: Play solo.");
                    play.Invoke();
                }
                else
                {
                    ModLog.Info("Self-test auto-run: start menu has no Play solo action yet.");
                }
            }

            return;
        }

        _menuSeen = -1f;
        var ready = Find<MainMenuReadyButton>();
        if (ready != null && ready.isActiveAndEnabled)
        {
            if (_lobbySeen < 0f) _lobbySeen = real;
            // 0.9.20: first the outfit menu with Horatio, each skin clicked and shot WITH the UI (steps a second apart)
            if (ModConfig.SelfTestCharacter.Value >= 0) _outfitStep = 99; // a vanilla wizard's balance run: no outfit shots
            if (real - _lobbySeen > 5f && _outfitStep < 99)
            {
                if (_outfitStep < 0) SelectHoratio();
                OutfitShots(real);
                return;
            }

            if (real - _lobbySeen > 5f && real >= _nextLobby)
            {
                _nextLobby = real + 15f;
                var mm = MainMenuManager.Instance;
                bool already = mm != null && mm.IsInitialized && mm.IsLocalPlayerReady();
                ModLog.Info($"Self-test auto-run: lobby: {(already ? "already ready, waiting for the run" : "ready")}.");
                if (!already)
                {
                    SelectHoratio();
                    ready.SetIsReady(true);
                }
            }
        }
        else
        {
            _lobbySeen = -1f;
        }
    }

    private static int _outfitStep = -1;
    private static float _outfitNext;
    private static string _outfitDir = "";

    /// <summary>
    /// 0.9.20 (review): in the lobby, with Horatio selected, opens the outfit menu, clicks each of his skins the way a
    /// button does (hover, then OutfitSelector.SelectOutfit) and saves a screenshot with the UI after each, then closes
    /// it. Into HourglassCaptures\outfit_&lt;time&gt;. The skin is put back by RestoreCharacter at the end. True when done.
    /// </summary>
    private static bool OutfitShots(float real)
    {
        if (_outfitStep >= 99) return true;
        if (real < _outfitNext) return false;
        var panel = Find<OutfitPanel>();
        var selector = Find<OutfitSelector>();
        int[] skins = { 1000, 1001, 1002, 1003 };
        try
        {
            if (_outfitStep < 0)
            {
                _outfitDir = $"outfit_{DateTime.Now:yyyyMMdd_HHmmss}";
                if (panel == null)
                {
                    ModLog.Info("Self-test auto-run: outfit shots: no outfit panel in the lobby; skipped.");
                    _outfitStep = 99;
                    return true;
                }

                panel.Open();
                ModLog.Info("Self-test auto-run: outfit shots: menu opened for Horatio.");
                _outfitStep = 0;
                _outfitNext = real + 1.5f;
                return false;
            }

            int i = _outfitStep / 2;
            if (i < skins.Length)
            {
                if (_outfitStep % 2 == 0)
                {
                    var button = selector != null ? selector.GetOutfitButton((SkinId)skins[i]) : null;
                    if (button != null)
                    {
                        panel?.OnHighlightStarted((SkinId)skins[i]);
                        selector!.SelectOutfit((SkinId)skins[i]);
                    }

                    var lp = SingletonPersistent<LocalPlayer>.Instance;
                    ModLog.Info($"Self-test auto-run: outfit shots: skin {skins[i]} {(button != null ? "clicked" : "has no button")}; " +
                                $"GetSelectedCharacter {(lp != null ? (int)lp.GetSelectedCharacter() : -1)}, GetSelectedSkin {(lp != null ? (int)lp.GetSelectedSkin() : -1)}.");
                    _outfitNext = real + 1.3f;
                }
                else
                {
                    DebugCapture.ShootUi(_outfitDir, $"outfit_{skins[i]}");
                    _outfitNext = real + 0.5f;
                }

                _outfitStep++;
                return false;
            }

            panel?.Close();
            ModLog.Info("Self-test auto-run: outfit shots: done, menu closed.");
        }
        catch (Exception ex)
        {
            ModLog.Info($"Self-test auto-run: outfit shots failed ({ex.Message}).");
        }

        _outfitStep = 99;
        _outfitNext = real + 1f;
        return false;
    }

    private static (CharacterId Char, SkinId Skin)? _origVanilla;
    private static bool _origHoratio;
    private static System.Collections.Generic.List<(ModifierIdentifier, int)>? _origModifiers;

    private static string AbstinenceMarker => System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "SpellBrigadeHourglassMage", "selftest-covenants.txt");
    private static bool _undoChecked;

    /// <summary>
    /// 0.9.23: on a normal (unarmed) start, if a self-test run set Abstinence and was cut short before putting the
    /// covenants back, the saved covenants go back now (from the marker; with no marker contents, Abstinence is just
    /// taken off). Once per game start, when the local player is there.
    /// </summary>
    public static void MaybeUndoAbstinence()
    {
        if (_undoChecked || ModConfig.VisualSelfTest.Value) return;
        var lp = SingletonPersistent<LocalPlayer>.Instance;
        if (lp == null) return;
        _undoChecked = true;
        try
        {
            if (!System.IO.File.Exists(AbstinenceMarker)) return;
            var text = System.IO.File.ReadAllText(AbstinenceMarker).Trim();
            var back = new Il2CppSystem.Collections.Generic.List<ModifierSelection>();
            if (text.Length > 0)
                foreach (var part in text.Split(';'))
                {
                    var kv = part.Split('=');
                    if (kv.Length == 2 && int.TryParse(kv[0], out var id) && int.TryParse(kv[1], out var n))
                        back.Add(new ModifierSelection { ModifierIdentifier = (ModifierIdentifier)id, StackNumber = n });
                }
            else
            {
                var cur = lp.GetActiveModifiers();
                if (cur != null)
                    foreach (var m in cur)
                        if (m != null && m.ModifierIdentifier != ModifierIdentifier.OneLessSpellMode)
                            back.Add(new ModifierSelection { ModifierIdentifier = m.ModifierIdentifier, StackNumber = m.StackNumber });
            }

            lp.SetActiveModifiers(back);
            MainMenuManager.Instance?.SetModifiersOnServer();
            System.IO.File.Delete(AbstinenceMarker);
            ModLog.Info($"Self-test auto-run: a cut-short balance run had set Abstinence; covenants put back ({back.Count}).");
        }
        catch (System.Exception ex)
        {
            ModLog.Info($"Self-test auto-run: couldn't put the covenants back ({ex.Message}).");
        }
    }

    /// <summary>
    /// 0.9.23 balance matrix (Stefan: the game's own covenant Abstinence, 3 stacks: one attack slot): the lobby's
    /// covenants with Abstinence at 3 for this run (the others as they were), put back with the character at the end.
    /// </summary>
    private static void Abstinence(LocalPlayer lp)
    {
        var cur = lp.GetActiveModifiers();
        bool already = false;
        if (_origModifiers == null)
        {
            _origModifiers = new System.Collections.Generic.List<(ModifierIdentifier, int)>();
            if (cur != null)
                foreach (var m in cur)
                    if (m != null) _origModifiers.Add((m.ModifierIdentifier, m.StackNumber));
        }

        var list = new Il2CppSystem.Collections.Generic.List<ModifierSelection>();
        if (cur != null)
            foreach (var m in cur)
            {
                if (m == null) continue;
                if (m.ModifierIdentifier == ModifierIdentifier.OneLessSpellMode)
                {
                    already = m.StackNumber >= 3;
                    continue;
                }

                list.Add(new ModifierSelection { ModifierIdentifier = m.ModifierIdentifier, StackNumber = m.StackNumber });
            }

        if (already) return;
        // a marker on disk: if the run is cut short (the game closed before the restore), the next normal start takes
        // Abstinence off again (MaybeUndoAbstinence)
        try
        {
            System.IO.File.WriteAllText(AbstinenceMarker, string.Join(";", _origModifiers!.ConvertAll(m => $"{(int)m.Item1}={m.Item2}")));
        }
        catch (System.Exception)
        {
            // the in-run restore still runs
        }

        list.Add(new ModifierSelection { ModifierIdentifier = ModifierIdentifier.OneLessSpellMode, StackNumber = 3 });
        lp.SetActiveModifiers(list);
        MainMenuManager.Instance?.SetModifiersOnServer();
        ModLog.Info("Self-test auto-run: lobby: covenant Abstinence x3 (one attack slot) for this balance run; the covenants are put back at the end.");
    }

    private static void Safe(System.Action a)
    {
        try
        {
            a();
        }
        catch (System.Exception ex)
        {
            ModLog.Info($"Self-test auto-run: covenant setup failed ({ex.Message}).");
        }
    }

    private static CharacterId? _origChar;
    private static SkinId? _origSkin;

    /// <summary>
    /// 0.9.18 (a round ran as Reginald: the game's own save, shared by every profile, had him selected): the lobby's
    /// character set to Horatio, with his saved skin, before ready. The save's own choice is remembered and put back by
    /// <see cref="RestoreCharacter"/> before the self-test quits.
    /// </summary>
    private static void SelectHoratio()
    {
        var lp = SingletonPersistent<LocalPlayer>.Instance;
        if (lp == null) return;
        if (ModConfig.SelfTestMatrix.Value) Safe(() => Abstinence(lp));
        var cur = lp.selectedCharacter;
        LobbyPatches.EnsureEntries(lp);
        SkinId skin;
        try { skin = lp.selectedSkinPerCharacter[CharacterSetup.Id]; } catch { skin = CharacterSetup.SkinIdValue; }
        if (_origChar == null)
        {
            // 0.9.22: whether Horatio was the selection, read before this run can make the game save another wizard
            try { _origHoratio = System.IO.File.Exists(SavePatches.SavePath) && SpellBrigadeHourglassMage.Core.ModSave.Load(SavePatches.SavePath).Selected; } catch { _origHoratio = false; }
        }

        _origChar ??= cur;
        _origSkin ??= skin;
        int vanilla = ModConfig.SelfTestCharacter.Value;
        if (vanilla >= 0)
        {
            // a balance run as a vanilla wizard, in its own selected skin
            var vc = (CharacterId)vanilla;
            if (cur != vc) lp.SetSelectedCharacter(vc);
            // 0.9.22: a set skin (the StarMage's Prestige skin starts with Smg, not Starfall)
            if (ModConfig.SelfTestSkin.Value >= 0)
            {
                try
                {
                    if (_origVanilla == null) _origVanilla = (vc, lp.GetSelectedSkin(vc));
                    lp.selectedSkinPerCharacter[vc] = (SkinId)ModConfig.SelfTestSkin.Value;
                }
                catch (Exception ex)
                {
                    ModLog.Info($"Self-test auto-run: lobby: couldn't set skin {ModConfig.SelfTestSkin.Value} ({ex.Message}).");
                }
            }

            MainMenuManager.Instance?.SyncCharacter(vc, lp.GetSelectedSkin(vc));
            ModLog.Info($"Self-test auto-run: lobby: the save had character {(int)cur}; character {vanilla} in skin {(int)lp.GetSelectedSkin(vc)} for this balance run, put back at the end.");
            return;
        }

        // 0.9.18: always Horatio in his first skin (Sandglass) for the test, synced to the lobby: two rounds ran as
        // Reginald, once with Horatio already selected in skin 1003 (the outfit-menu bug)
        if (cur != CharacterSetup.Id) lp.SetSelectedCharacter(CharacterSetup.Id);
        lp.selectedSkinPerCharacter[CharacterSetup.Id] = CharacterSetup.SkinIdValue;
        MainMenuManager.Instance?.SyncCharacter(CharacterSetup.Id, CharacterSetup.SkinIdValue);
        ModLog.Info($"Self-test auto-run: lobby: the save had character {(int)cur}, Hourglass skin {(int)skin}; Horatio in skin {(int)CharacterSetup.SkinIdValue} for the test, both put back at the end.");
        // 0.9.19: what the outfit menu, the lobby sync and the run's spawn see (the game's getters; before 0.8.14 Reginald)
        try
        {
            ModLog.Info($"Self-test auto-run: lobby: GetSelectedCharacter {(int)lp.GetSelectedCharacter()}, GetSelectedSkin {(int)lp.GetSelectedSkin()} " +
                        $"({((int)lp.GetSelectedCharacter() == (int)CharacterSetup.Id ? "Horatio: the outfit menu lists his skins" : "NOT Horatio")}).");
        }
        catch (Exception ex)
        {
            ModLog.Info($"Self-test auto-run: lobby: the getters threw ({ex.Message}).");
        }
    }

    /// <summary>Puts the save's selected character back (before the self-test quits the game).</summary>
    public static void RestoreCharacter()
    {
        if (_origChar is not { } c) return;
        // never put another wizard back over a Horatio selection: the mod's own save says whether he was selected
        // (before 0.8.14's fix the game's getters answered Reginald for him)
        try
        {
            if (c != CharacterSetup.Id && _origHoratio)
            {
                ModLog.Info($"Self-test auto-run: the save had character {(int)c}, but the mod's save says Horatio was selected: Horatio stays.");
                c = CharacterSetup.Id;
            }
        }
        catch (Exception)
        {
            // keep c
        }

        try
        {
            var lp = SingletonPersistent<LocalPlayer>.Instance;
            if (lp != null)
            {
                if (_origSkin is { } sk) lp.selectedSkinPerCharacter[CharacterSetup.Id] = sk;
                if (_origVanilla is { } ov) lp.selectedSkinPerCharacter[ov.Char] = ov.Skin;
                if (_origModifiers != null)
                {
                    var back = new Il2CppSystem.Collections.Generic.List<ModifierSelection>();
                    foreach (var (id, n) in _origModifiers) back.Add(new ModifierSelection { ModifierIdentifier = id, StackNumber = n });
                    lp.SetActiveModifiers(back);
                    ModLog.Info($"Self-test auto-run: covenants put back ({_origModifiers.Count}).");
                    _origModifiers = null;
                    try { System.IO.File.Delete(AbstinenceMarker); } catch (System.Exception) { }
                }
                lp.SetSelectedCharacter(c);
            }

            ModLog.Info($"Self-test auto-run: character {(int)c} and Hourglass skin {(_origSkin is { } k ? (int)k : -1)} selected again, as the save had them.");
        }
        catch (Exception ex)
        {
            ModLog.Info($"Self-test auto-run: couldn't put character {(int)c} back ({ex.Message}).");
        }

        _origChar = null;
        _origSkin = null;
    }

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
