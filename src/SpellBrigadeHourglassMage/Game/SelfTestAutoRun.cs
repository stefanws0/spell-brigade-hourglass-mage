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

    public static void Tick(float real)
    {
        if (!ModConfig.VisualSelfTest.Value || !ModConfig.SelfTestAutoRun.Value || real < _nextLook) return;
        _nextLook = real + 1f; // the object search is slow: once a second
        if (SpellBrigadeHourglassMage.Spell.Horatios.LocalHoratio != null)
        {
            if (!_inRunLogged)
            {
                _inRunLogged = true;
                ModLog.Info("Self-test auto-run: in a run as Horatio; the self-test takes over.");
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
            ModLog.Info($"Self-test auto-run: scene '{scene}', start menu {(menu == null ? "none" : menu.isActiveAndEnabled ? "active" : "inactive")}, " +
                        $"ready button {(rb == null ? "none" : rb.isActiveAndEnabled ? "active" : "inactive")}, timeScale {Time.timeScale:0.##}.");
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

    private static CharacterId? _origChar;

    /// <summary>
    /// 0.9.18 (a round ran as Reginald: the game's own save, shared by every profile, had him selected): the lobby's
    /// character set to Horatio, with his saved skin, before ready. The save's own choice is remembered and put back by
    /// <see cref="RestoreCharacter"/> before the self-test quits.
    /// </summary>
    private static void SelectHoratio()
    {
        var lp = SingletonPersistent<LocalPlayer>.Instance;
        if (lp == null) return;
        var cur = lp.selectedCharacter;
        if (cur == CharacterSetup.Id) return;
        _origChar ??= cur;
        lp.SetSelectedCharacter(CharacterSetup.Id);
        LobbyPatches.EnsureEntries(lp);
        SkinId skin;
        try { skin = lp.selectedSkinPerCharacter[CharacterSetup.Id]; } catch { skin = CharacterSetup.SkinIdValue; }
        MainMenuManager.Instance?.SyncCharacter(CharacterSetup.Id, skin);
        ModLog.Info($"Self-test auto-run: lobby: the save had character {(int)cur} selected; Horatio (skin {(int)skin}) for the test, put back at the end.");
    }

    /// <summary>Puts the save's selected character back (before the self-test quits the game).</summary>
    public static void RestoreCharacter()
    {
        if (_origChar is not { } c) return;
        try
        {
            var lp = SingletonPersistent<LocalPlayer>.Instance;
            if (lp != null) lp.SetSelectedCharacter(c);
            ModLog.Info($"Self-test auto-run: character {(int)c} selected again, as the save had it.");
        }
        catch (Exception ex)
        {
            ModLog.Info($"Self-test auto-run: couldn't put character {(int)c} back ({ex.Message}).");
        }

        _origChar = null;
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
