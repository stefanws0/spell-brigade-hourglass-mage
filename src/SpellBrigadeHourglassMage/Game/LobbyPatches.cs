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
