namespace SpellBrigadeHourglassMage.Game;

using System;
using System.IO;
using BepInEx;
using HarmonyLib;
using SpellBrigadeHourglassMage.Core;
using Il2CppList = Il2CppSystem.Collections.Generic;

/// <summary>
/// Keeps the modded CharacterId/SkinId out of the game's own save. ToSaveData hands the game's live dictionaries to
/// the save object, so the save object gets filtered copies instead (the live game state is not touched). The mod's
/// selection and rank go to BepInEx/config/SpellBrigadeHourglassMage/save.json and are put back after loading.
/// </summary>
[HarmonyPatch]
internal static class SavePatches
{
    public static string SavePath => Path.Combine(Paths.ConfigPath, "SpellBrigadeHourglassMage", "save.json");

    [HarmonyPostfix]
    [HarmonyPatch(typeof(LocalPlayer), nameof(LocalPlayer.ToSaveData))]
    private static void Strip(PlayerSaveData __result)
    {
        if (__result == null) return;
        try
        {
            var mine = ModSave.Load(SavePath);
            int selected = (int)__result.SelectedCharacter;
            mine.Selected = selected == Ids.CharacterId;
            __result.SelectedCharacter = (CharacterId)ModSave.VanillaSelection(selected, mine.VanillaFallbackCharacter);

            var ranks = __result.RankProgressPerCharacter;
            if (ranks != null && ranks.ContainsKey(CharacterSetup.Id))
            {
                var r = ranks[CharacterSetup.Id];
                mine.HasRank = true;
                mine.Rank = r.CurrentRank;
                mine.RankProgress = r.ProgressTowardsNextRank;
                mine.Prestige = r.Prestige;
                var copy = new Il2CppList.Dictionary<CharacterId, CharacterRankProgress>();
                foreach (var kv in ranks)
                    if (kv.Key != CharacterSetup.Id)
                        copy[kv.Key] = kv.Value;
                __result.RankProgressPerCharacter = copy;
            }

            var skins = __result.SelectedSkinPerCharacter;
            if (skins != null && skins.ContainsKey(CharacterSetup.Id))
            {
                mine.SelectedSkin = (int)skins[CharacterSetup.Id];
                var copy = new Il2CppList.Dictionary<CharacterId, SkinId>();
                foreach (var kv in skins)
                    if (kv.Key != CharacterSetup.Id && !Skins.IsOurs((int)kv.Value))
                        copy[kv.Key] = kv.Value;
                __result.SelectedSkinPerCharacter = copy;
            }

            var bonuses = __result.ActiveCharacterBonuses;
            if (bonuses != null)
            {
                bool any = false;
                foreach (var b in bonuses)
                    if (b != null && b.TargetCharacterId == CharacterSetup.Id)
                        any = true;
                if (any)
                {
                    var copy = new Il2CppList.List<CharacterBonusSaveData>();
                    foreach (var b in bonuses)
                        if (b != null && b.TargetCharacterId != CharacterSetup.Id)
                            copy.Add(b);
                    __result.ActiveCharacterBonuses = copy;
                }
            }

            mine.Save(SavePath);
        }
        catch (Exception ex)
        {
            ModLog.Error($"Save: could not strip the Hourglass Mage from the game's save: {ex}");
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(LocalPlayer), nameof(LocalPlayer.SetSaveData))]
    private static void Restore(LocalPlayer __instance)
    {
        try
        {
            if (!File.Exists(SavePath)) return;
            var mine = ModSave.Load(SavePath);
            if (!CharacterSetup.Ensure()) return;
            LobbyPatches.EnsureEntries(__instance);
            if (mine.HasRank)
            {
                var p = __instance.GetCharacterRankManager()?.GetOrCreateProgressForCharacter(CharacterSetup.Id);
                if (p != null)
                {
                    p.CurrentRank = mine.Rank;
                    p.ProgressTowardsNextRank = mine.RankProgress;
                    p.Prestige = mine.Prestige;
                }
            }

            // the skin Horatio wears (0.8.0+), back to the Sandglass if that one is switched off or (0.8.20) still locked
            SkinLocks.Reset();
            int skin = SkinUnlocks.Wearable(mine.SelectedSkin, ModConfig.SkinEnabled, SkinLocks.Unlocked);
            var skinMap = __instance.selectedSkinPerCharacter;
            if (skinMap != null) skinMap[CharacterSetup.Id] = (SkinId)skin;
            if (mine.Selected)
            {
                // set the field directly: the public setter insists on an initialised LocalPlayer
                __instance.selectedCharacter = CharacterSetup.Id;
            }

            ModLog.Info($"Save: restored the Hourglass Mage (selected {mine.Selected}, skin {skin}, rank {mine.Rank}, prestige {mine.Prestige}).");
        }
        catch (Exception ex)
        {
            ModLog.Error($"Save: could not restore the Hourglass Mage: {ex}");
        }
    }
}
