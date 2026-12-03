namespace SpellBrigadeHourglassMage.Game;

using System;
using HarmonyLib;
using SpellBrigadeHourglassMage.Core;

/// <summary>Places where the game only expects its own CharacterIds/SkinIds.</summary>
[HarmonyPatch]
internal static class LobbyPatches
{
    /// <summary>The game checks Enum.IsDefined, which a modded id can never pass.</summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(LocalPlayer), nameof(LocalPlayer.IsValidCharacter))]
    private static void ValidCharacter(CharacterId character, ref bool __result)
    {
        if ((int)character == Ids.CharacterId) __result = CharacterSetup.Ensure();
    }

    /// <summary>
    /// 0.8.18: CharacterSelectionResolver (used by the Wizards panel's Open and OnSelected, the character buttons'
    /// confirm and the selection getters) keeps a character only when this passes it, else it answers Reginald. Opening
    /// the Wizards panel with Horatio picked resolved him to Reginald and selected Reginald.
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(CharacterAvailabilityChecker), nameof(CharacterAvailabilityChecker.IsCharacterAvailable))]
    private static void CharacterAvailable(CharacterId character, ref bool __result)
    {
        if ((int)character == Ids.CharacterId) __result = SelectionFix.CharacterAvailable((int)character, __result, CharacterSetup.Ensure());
    }

    /// <summary>0.8.18: the same for his skins (ResolveSkin falls back to the default skin). 0.8.20: a locked skin is not available.</summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(CharacterAvailabilityChecker), nameof(CharacterAvailabilityChecker.IsSkinAvailable))]
    private static void SkinAvailable(SkinId skin, ref bool __result)
    {
        if (Skins.IsOurs((int)skin))
            __result = SelectionFix.SkinAvailable((int)skin, __result, CharacterSetup.Ensure(), SkinLocks.Wearable);
    }

    /// <summary>
    /// 0.8.14: the game's GetSelectedCharacter answers Reginald (0) while the stored selection is the Hourglass Mage
    /// (its own enum check is compiled into the getter). Everything that asks it (the outfit menu's skin list and its
    /// click, the lobby sync, the run's spawn) then saw Reginald. While the field says the Hourglass Mage, so does this.
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(LocalPlayer), nameof(LocalPlayer.GetSelectedCharacter))]
    private static void SelectedCharacter(LocalPlayer __instance, ref CharacterId __result)
    {
        int field = (int)__instance.selectedCharacter;
        if (field != Ids.CharacterId) return;
        __result = (CharacterId)SelectionFix.Character(field, (int)__result, CharacterSetup.Ensure());
    }

    /// <summary>
    /// 0.8.14: the same for the skin: while the Hourglass Mage is selected, his stored skin. 0.8.20: the Sandglass while
    /// the stored skin is locked.
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(LocalPlayer), nameof(LocalPlayer.GetSelectedSkin), new Type[0])]
    private static void SelectedSkin(LocalPlayer __instance, ref SkinId __result)
    {
        if ((int)__instance.selectedCharacter != Ids.CharacterId || !CharacterSetup.Ensure()) return;
        __result = (SkinId)SelectionFix.Skin(Ids.CharacterId, (int)__result, StoredSkin(__instance), SkinLocks.Wearable);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(LocalPlayer), nameof(LocalPlayer.GetSelectedSkin), typeof(CharacterId))]
    private static void SelectedSkinOf(LocalPlayer __instance, CharacterId character, ref SkinId __result)
    {
        if ((int)character != Ids.CharacterId || !CharacterSetup.Ensure()) return;
        __result = (SkinId)SelectionFix.Skin(Ids.CharacterId, (int)__result, StoredSkin(__instance), SkinLocks.Wearable);
    }

    private static int StoredSkin(LocalPlayer lp)
    {
        try
        {
            var map = lp.selectedSkinPerCharacter;
            return map != null && map.ContainsKey(CharacterSetup.Id) ? (int)map[CharacterSetup.Id] : Ids.SkinId;
        }
        catch (Exception)
        {
            return Ids.SkinId;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(LocalPlayer), nameof(LocalPlayer.IsValidSkin))]
    private static void ValidSkin(SkinId skin, ref bool __result)
    {
        if (Skins.IsOurs((int)skin)) __result = CharacterSetup.Ensure() && CharacterSetup.IsOurSkin((int)skin);
    }

    /// <summary>
    /// SyncCharacter reads RankProgressPerCharacter[id] and GetSelectedSkin() reads selectedSkinPerCharacter[id] with
    /// the throwing indexer. Make sure both have an entry for the Hourglass Mage.
    /// </summary>
    public static void EnsureEntries(LocalPlayer? lp)
    {
        if (lp == null) return;
        try
        {
            lp.GetCharacterRankManager()?.GetOrCreateProgressForCharacter(CharacterSetup.Id);
            var skins = lp.selectedSkinPerCharacter;
            if (skins != null && !skins.ContainsKey(CharacterSetup.Id)) skins[CharacterSetup.Id] = CharacterSetup.SkinIdValue;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("entries", ex, UnityEngine.Time.realtimeSinceStartup);
        }
    }

    private static LocalPlayer? Local => SingletonPersistent<LocalPlayer>.Instance;

    [HarmonyPrefix]
    [HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.SyncCharacter), new Type[0])]
    private static void BeforeSync()
    {
        var lp = Local;
        if (lp != null && (int)lp.selectedCharacter == Ids.CharacterId) EnsureEntries(lp);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.SyncCharacter), typeof(CharacterId), typeof(SkinId))]
    private static void BeforeSyncWith(CharacterId characterId)
    {
        if ((int)characterId == Ids.CharacterId) EnsureEntries(Local);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(LocalPlayer), nameof(LocalPlayer.SetSelectedCharacter))]
    private static void AfterSelect(LocalPlayer __instance, CharacterId character)
    {
        if ((int)character == Ids.CharacterId) EnsureEntries(__instance);
    }

    /// <summary>The menu music adds a layer per character by FMOD label; the mod's character uses Eugenie's.</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(MusicSystem), nameof(MusicSystem.SetCharacter))]
    private static void MusicLabel(ref string characterName)
    {
        if (characterName == Ids.CharacterId.ToString() || characterName == "HourglassMage") characterName = "IllusionMage";
    }
}
