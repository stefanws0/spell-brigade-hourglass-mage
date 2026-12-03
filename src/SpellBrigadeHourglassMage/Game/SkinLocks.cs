namespace SpellBrigadeHourglassMage.Game;

using System;
using HarmonyLib;
using SpellBrigadeHourglassMage.Core;

/// <summary>
/// 0.8.20: Horatio's skins unlock by his rank and prestige (<see cref="SkinUnlocks"/>). The outfit menu asks
/// CharacterSkinResource.IsLockedByProgression for every lock (button thumbnail, can it be picked, the panel's
/// darkened preview), so answering it for his skins gives them the game's own locked look. The panel's text slot shows
/// our lock line instead of a challenge (his skins have none). A saved or selected skin that is locked falls back to
/// the Sandglass (<see cref="LobbyPatches"/>, <see cref="SavePatches"/>).
/// </summary>
[HarmonyPatch]
internal static class SkinLocks
{
    private static ModSave? _save;

    /// <summary>Every skin open: the Debug switch, or a test run that needs all skins (self-test, skin tour without "unlocks").</summary>
    public static bool UnlockAll
    {
        get
        {
            try
            {
                if (ModConfig.UnlockAllSkins.Value) return true;
                if (ModConfig.VisualSelfTest.Value) return true;
                var tour = ModConfig.SkinCaptureTour.Value ?? "";
                return tour.Trim().Length > 0 && !SkinCaptureTour.ControlsUnlocks;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    /// <summary>Horatio's rank and prestige: the game's live numbers, else the mod's save.</summary>
    public static (int Rank, int Prestige) Progress()
    {
        try
        {
            var mgr = SingletonPersistent<LocalPlayer>.Instance?.GetCharacterRankManager();
            var dict = mgr?.RankProgressPerCharacter;
            if (dict != null && dict.ContainsKey(CharacterSetup.Id))
            {
                var p = dict[CharacterSetup.Id];
                if (p != null) return (p.CurrentRank, p.Prestige);
            }
        }
        catch (Exception)
        {
            // fall through to the mod's save
        }

        _save ??= ModSave.Load(SavePatches.SavePath);
        return _save.HasRank ? (_save.Rank, _save.Prestige) : (1, 0);
    }

    public static bool Unlocked(int skinId)
    {
        if (!Skins.IsOurs(skinId) || skinId == Ids.SkinId) return true;
        var (rank, prestige) = Progress();
        return SkinUnlocks.IsUnlocked(skinId, rank, prestige, UnlockAll);
    }

    /// <summary>A skin Horatio can wear now: built, switched on and unlocked.</summary>
    public static bool Wearable(int skinId) => CharacterSetup.IsOurSkin(skinId) && Unlocked(skinId);

    /// <summary>
    /// The game's lock check, answered for Horatio's skins without running the game's own (it looks up challenges and
    /// prestige rewards by character, which he has none of).
    /// </summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(CharacterSkinResource), nameof(CharacterSkinResource.IsLockedByProgression))]
    private static bool LockedByProgression(CharacterSkinResource __instance, ref bool __result)
    {
        try
        {
            int id = (int)__instance.SkinId;
            if (!Skins.IsOurs(id)) return true;
            __result = !Unlocked(id);
            LogState("lock check");

            return false;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("skinlock", ex, UnityEngine.Time.realtimeSinceStartup);
            return true;
        }
    }

    /// <summary>The outfit panel for a locked skin of Horatio's: our lock line where the tagline goes.</summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(OutfitPanel), nameof(OutfitPanel.Display))]
    private static void PanelDisplay(OutfitPanel __instance, SkinId selectedSkinId)
    {
        try
        {
            int id = (int)selectedSkinId;
            if (!Skins.IsOurs(id) || Unlocked(id)) return;
            var desc = __instance.outfitDescription;
            if (desc == null) return;
            desc.SetEntry(SkinUnlocks.LockKey(id));
            desc.RefreshString();
            desc.gameObject.SetActive(true);
            ModLog.InfoOnce("skinlock-text-" + id, $"Skin locks: outfit panel shows \"{SkinUnlocks.LockText(id)}\" for skin {id}.");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("skinlock-text", ex, UnityEngine.Time.realtimeSinceStartup);
        }
    }

    private static (int, int, bool) _lastState = (-1, -1, false);
    private static bool _menuOpened = true;

    /// <summary>
    /// 0.9.37: logs Horatio's live rank and prestige and which skins are locked: once each time the outfit menu opens,
    /// and whenever the answer changes (never every frame).
    /// </summary>
    private static void LogState(string where)
    {
        var (rank, prestige) = Progress();
        var state = (rank, prestige, UnlockAll);
        if (!_menuOpened && state == _lastState) return;
        _menuOpened = false;
        _lastState = state;
        ModLog.Info($"Skin locks ({where}): {SkinUnlocks.Summary(rank, prestige, state.Item3)}.");
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(OutfitPanel), nameof(OutfitPanel.Open))]
    private static void PanelOpen()
    {
        try
        {
            _menuOpened = true;
            LogState("outfit menu opened");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("skinlock-log", ex, UnityEngine.Time.realtimeSinceStartup);
        }
    }

    private static bool _recovering;

    /// <summary>0.9.37: a broken-off run is being recovered (see <see cref="SkinUnlocks.RankMaySet"/>).</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(RunProgressOriginator), nameof(RunProgressOriginator.Restore))]
    private static void RecoveryStart() => _recovering = true;

    [HarmonyPostfix]
    [HarmonyPatch(typeof(RunProgressOriginator), nameof(RunProgressOriginator.Restore))]
    private static void RecoveryEnd() => _recovering = false;

    /// <summary>
    /// 0.9.37: the recovery writes the broken-off run's rank back. For Horatio it may come from another r2modman
    /// profile or a test tour (the note is one per PC), so his rank stays the one from this profile's mod save.
    /// </summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(CharacterRankProgression), nameof(CharacterRankProgression.SetRankProgression))]
    private static bool SetRank(CharacterId characterId, int rank, float rankProgress)
    {
        if (SkinUnlocks.RankMaySet((int)characterId, _recovering)) return true;
        _recovering = false; // the recovery sets one rank; never hold up a later one (the end of a run) if its postfix didn't run
        var (now, prestige) = Progress();
        ModLog.Info($"Skin locks: a recovered run wanted {Texts.Name}'s rank set to {rank} ({rankProgress:0.##}); kept rank {now}, prestige {prestige} from the mod's save.");
        return false;
    }

    /// <summary>Forget the cached mod save (the skin tour changes the live numbers; the save is re-read when they are missing).</summary>
    public static void Reset() => _save = null;
}
