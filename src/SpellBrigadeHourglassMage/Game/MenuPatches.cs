namespace SpellBrigadeHourglassMage.Game;

using System;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Core;
using UnityEngine;

/// <summary>Character-select button and the 3D model in the menu.</summary>
[HarmonyPatch]
internal static class MenuPatches
{
    /// <summary>
    /// The 17 buttons are placed by hand in the scene; the 18th grid cell ("CharacterSelectButton (17)") is an empty
    /// placeholder. Put a copy of a real button in its place and add it to the selector's list, before the game
    /// hands out characters to buttons.
    /// </summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(CharacterSelector), nameof(CharacterSelector.InitializeCharacterButtons))]
    private static void AddButton(CharacterSelector __instance)
    {
        try
        {
            var buttons = __instance.characterButtons;
            if (buttons == null || buttons.Count == 0 || !CharacterSetup.Ensure()) return;
            foreach (var b in buttons)
                if (b != null && b.gameObject.name.EndsWith(" (Hourglass)", StringComparison.Ordinal))
                    return;

            ModLog.Step("MenuPatches: cloning a character button");
            var template = buttons[buttons.Count - 1];
            var parent = template.transform.parent;
            Transform? placeholder = null;
            for (int i = 0; i < parent.childCount; i++)
            {
                var c = parent.GetChild(i);
                if (c.name.StartsWith("CharacterSelectButton", StringComparison.Ordinal) && c.GetComponent<CharacterButton>() == null)
                {
                    placeholder = c;
                    break;
                }
            }

            var clone = UnityEngine.Object.Instantiate(template.gameObject, parent);
            clone.name = "CharacterSelectButton (Hourglass)";
            if (placeholder != null)
            {
                clone.transform.SetSiblingIndex(placeholder.GetSiblingIndex());
                placeholder.gameObject.SetActive(false);
            }
            else ModLog.Warn("No empty slot in the character grid; the Hourglass Mage button goes at the end.");

            buttons.Add(clone.GetComponent<CharacterButton>());
            ModLog.Info($"Character-select button added ({buttons.Count} buttons).");
        }
        catch (Exception ex)
        {
            ModLog.Error($"Could not add the character-select button: {ex}");
        }
    }

    /// <summary>
    /// The TRAITS list is built from UniqueModifiers, which the Hourglass Mage doesn't use (its perk is the mod's own
    /// system). Add a row the same way the game does: an instance of the stat-entry prefab with a localized entry.
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(CharacterUIVisualizer), nameof(CharacterUIVisualizer.Visualize))]
    private static void TraitRow(CharacterUIVisualizer __instance, CharacterResource characterConfig)
    {
        if (!CharacterSetup.IsOurs(characterConfig)) return;
        try
        {
            var prefab = __instance.statEntryPrefab;
            var parent = __instance.statEntryParent;
            if (prefab == null || parent == null) return;
            ModLog.StepOnce("trait", "MenuPatches: trait row");
            var row = UnityEngine.Object.Instantiate(prefab, parent);
            row.name = "HourglassMage_LastGrainTrait";
            // non-generic lookup: the generic GetComponentIn*<T> overloads can throw a VerificationException here
            var panel = row.GetComponent<StatEntryPanel>()
                        ?? row.GetComponentInChildren(Il2CppInterop.Runtime.Il2CppType.Of<StatEntryPanel>(), true)?.TryCast<StatEntryPanel>();
            if (panel != null) panel.SetText(Texts.TraitKey, "");
            row.transform.SetAsFirstSibling();
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("trait", ex, Time.realtimeSinceStartup);
        }
    }

    /// <summary>
    /// Every CharacterModelVisualizer (your preview and the four lobby seats) builds a SkinId → model dictionary in
    /// Awake and throws for skins it doesn't know. Add a copy of Eugenie's menu model with the hourglass mesh.
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(CharacterModelVisualizer), nameof(CharacterModelVisualizer.Awake))]
    private static void AddMenuModel(CharacterModelVisualizer __instance)
    {
        try
        {
            var models = __instance.characterModels;
            if (models == null || !CharacterSetup.Ensure()) return;
            if (!models.ContainsKey((SkinId)Ids.DonorSkinId))
            {
                ModLog.WarnOnce("menuvis", $"A CharacterModelVisualizer ({__instance.name}) has no Eugenie model to copy.");
                return;
            }

            foreach (var (info, _, _) in CharacterSetup.Built)
            {
                var id = (SkinId)info.SkinId;
                if (models.ContainsKey(id)) continue;
                ModLog.Step($"MenuPatches: cloning a menu model ({info.Key})");
                var template = models[(SkinId)Ids.DonorSkinId];
                var clone = UnityEngine.Object.Instantiate(template.gameObject, template.transform.parent);
                clone.name = "VisualForMenu_HourglassMage_Skin" + info.Index;
                clone.SetActive(false);
                var visual = clone.GetComponent<MenuSkinVisual>();
                visual.SkinId = id;
                var body = ModelAssets.FindBody(clone);
                if (body != null) ModelAssets.ApplyModel(body, "menu model " + info.Key, info);
                models.Add(id, visual);

                var old = __instance.CharacterSkinVisuals;
                if (old != null)
                {
                    var arr = new Il2CppReferenceArray<MenuSkinVisual>(old.Length + 1);
                    for (int i = 0; i < old.Length; i++) arr[i] = old[i];
                    arr[old.Length] = visual;
                    __instance.CharacterSkinVisuals = arr;
                }
            }

            ModLog.InfoOnce("menuvis-ok", "Hourglass Mage menu model added to the character previews.");
        }
        catch (Exception ex)
        {
            ModLog.Error($"Could not add the menu model: {ex}");
        }
    }
    private static readonly System.Collections.Generic.Dictionary<IntPtr, (int skin, bool ready)> LastShown = new();

    /// <summary>
    /// The game's menu models have no per-wizard select pose (they play the gameplay Idle). When a preview or lobby seat
    /// switches to the Hourglass Mage, or its player turns ready, play our Select hop; MenuIdle runs on its own.
    /// </summary>
    [HarmonyPostfix]
    [HarmonyPatch(typeof(CharacterModelVisualizer), nameof(CharacterModelVisualizer.Show))]
    private static void OnShow(CharacterModelVisualizer __instance, SkinId __0, bool __1)
    {
        try
        {
            int skin = (int)__0;
            var key = __instance.Pointer;
            LastShown.TryGetValue(key, out var last);
            LastShown[key] = (skin, __1);
            if (!CharacterSetup.IsOurSkin(skin)) return;
            bool switched = last.skin != skin, readied = __1 && !last.ready;
            if (!switched && !readied) return;
            var models = __instance.characterModels;
            if (models == null || !models.ContainsKey(__0)) return;
            var anim = OwnRig.FindAnimatorBelow(models[__0].transform);
            if (anim == null) return;
            anim.PlaySelect();
            ModLog.InfoOnce("menu-select", $"Hourglass Mage select hop played ({(readied ? "ready" : "selected")}).");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("menushow", ex, Time.realtimeSinceStartup);
        }
    }
}
