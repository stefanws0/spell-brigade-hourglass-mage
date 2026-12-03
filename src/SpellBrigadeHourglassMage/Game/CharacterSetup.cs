namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using HarmonyLib;
using SpellBrigadeHourglassMage.Core;
using Unity.Netcode;
using UnityEngine;
using Il2CppList = Il2CppSystem.Collections.Generic;

/// <summary>
/// Creates the Hourglass Mage's CharacterResource, CharacterSkinResource and gameplay prefab (copies of Eugenie's)
/// and appends them to the game's two static repository lists.
/// </summary>
internal static class CharacterSetup
{
    /// <summary>The skins added to the character (key and SkinId), for the self-test; empty until it was added.</summary>
    public static string BuiltSkins = "";

    public static CharacterResource? Resource { get; private set; }

    /// <summary>The first skin (Sandglass) and its gameplay prefab.</summary>
    public static CharacterSkinResource? Skin { get; private set; }
    public static GameObject? Prefab { get; private set; }

    /// <summary>Every skin that is switched on (Sandglass always; the others unless their Model.*Skin setting is off).</summary>
    public static readonly List<(SkinInfo Info, CharacterSkinResource Resource, GameObject Prefab)> Built = new();

    public static IEnumerable<SkinInfo> EnabledSkins()
    {
        foreach (var s in Skins.All)
            if (s == Skins.Sandglass || ModConfig.SkinEnabled(s.SkinId))
                yield return s;
    }

    /// <summary>One of our skins that exists in this game (built and switched on).</summary>
    public static bool IsOurSkin(int skinId)
    {
        foreach (var b in Built)
            if (b.Info.SkinId == skinId)
                return true;
        return false;
    }

    public static CharacterSkinResource? SkinResource(int skinId)
    {
        foreach (var b in Built)
            if (b.Info.SkinId == skinId)
                return b.Resource;
        return null;
    }

    private static bool _building;
    private static bool _failed;

    public static CharacterId Id => (CharacterId)Ids.CharacterId;
    public static SkinId SkinIdValue => (SkinId)Ids.SkinId;

    /// <summary>Builds everything once; safe to call often. Returns false while the game's data isn't loaded.</summary>
    public static bool Ensure()
    {
        if (Resource != null && Skin != null) return true;
        if (_building || _failed) return false;
        _building = true;
        try
        {
            // the game's Get() loads each list from Resources on first use (our postfixes see _building and step aside)
            var chars = CharacterResourceRepository.CharacterResources ?? CharacterResourceRepository.Get();
            var skins = CharacterSkinResourceRepository.CharacterSkinResources ?? CharacterSkinResourceRepository.Get();
            if (chars == null || skins == null) return false;

            CharacterResource? donor = null;
            foreach (var r in chars)
                if (r != null && (int)r.Id == Ids.DonorCharacterId) donor = r;
            CharacterSkinResource? donorSkin = null;
            foreach (var s in skins)
                if (s != null && (int)s.SkinId == Ids.DonorSkinId) donorSkin = s;
            if (donor == null || donorSkin == null || donorSkin.GameplayPrefab == null)
            {
                ModLog.Error("Eugenie (IllusionMage) or her first skin was not found in the game's data; the Hourglass Mage is not added.");
                _failed = true;
                return false;
            }

            var portrait = TextureFiles.Sprite("Portrait.png");
            var locked = TextureFiles.Sprite("PortraitLocked.png");
            var ingame = TextureFiles.Sprite("PortraitGameplay.png");
            var built = new List<(SkinInfo, CharacterSkinResource, GameObject)>();
            foreach (var info in EnabledSkins())
            {
                ModLog.Step($"CharacterSetup: building prefab {info.Key}");
                var prefab = BuildPrefab(donorSkin.GameplayPrefab.gameObject, info);
                ModLog.Step($"CharacterSetup: skin resource {info.Key}");
                var skin = UnityEngine.Object.Instantiate(donorSkin);
                skin.name = "CharacterSkin_HourglassMage_" + info.Index;
                skin.hideFlags = HideFlags.DontUnloadUnusedAsset;
                skin.SkinId = (SkinId)info.SkinId;
                skin.NameEntry = info.NameKey;
                skin.DescriptionEntry = info.DescriptionKey;
                skin.IsIncludedInDemo = true;
                skin.GameplayPrefab = prefab.GetComponent<NetworkObject>();
                // 0.8.15: each skin its own portraits (the outfit buttons showed the Sandglass four times); Horatio's
                // shared ones stand in for any that is missing
                skin.PortraitImage = TextureFiles.Sprite(info.PortraitFile) ?? portrait ?? skin.PortraitImage;
                skin.PortraitLockedImage = TextureFiles.Sprite(info.PortraitLockedFile) ?? locked ?? skin.PortraitLockedImage;
                skin.GameplayPortrait = TextureFiles.Sprite(info.PortraitGameplayFile) ?? ingame ?? skin.GameplayPortrait;
                built.Add((info, skin, prefab));
            }

            ModLog.Step("CharacterSetup: character resource");
            var res = UnityEngine.Object.Instantiate(donor); // copies stats, emotes, sprites, spells, seat height
            res.name = "HourglassMage";
            res.hideFlags = HideFlags.DontUnloadUnusedAsset;
            res.Id = Id;
            res.DefaultSkin = SkinIdValue;
            res.CharacterSkins = new Il2CppList.List<CharacterSkinResource>();
            foreach (var b in built) res.CharacterSkins.Add(b.Item2);
            res.UniqueModifiers = new Il2CppList.List<UniqueModifier>(); // Last Grain is the mod's own system
            // 0.9.21 (Stefan): a small passive stat like the vanilla wizards' (XP gain +3 by default)
            res.Modifiers = new Il2CppList.List<StartingStatModifier>();
            if (Math.Abs(ModConfig.PassiveValue.Value) > 0.0001f)
            {
                var mod = new StartingStatModifier();
                mod.StatType = ModConfig.PassiveStat.Value;
                mod.Value = ModConfig.PassiveValue.Value;
                res.Modifiers.Add(mod);
            }

            ModLog.Info($"{Texts.Name} passive: {(res.Modifiers.Count > 0 ? $"{ModConfig.PassiveStat.Value} {ModConfig.PassiveValue.Value:+0.##;-0.##}" : "none")}.");
            res.CharacterSelectionOrder = 18;
            if (Spell.BorrowedTime.InitialSpell is { } spell) res.InitialSpell = spell; // Borrowed Time (0.7.0)
            res.InitialPrestigeSpell = (SpellType)SkinUnlocks.PrestigeSpell; // 0.8.20: the Cuckoo Clock starts with the Fist
            if (portrait != null) res.MainMenuPortrait = portrait;
            if (locked != null) res.MainMenuLockedPortrait = locked;
            var icon = TextureFiles.Sprite("TraitIcon.png");
            if (icon != null) res.miniIcon = icon; // the icon next to TRAITS, and the title icon
            SetEmotes(res);
            res.IsComingSoon = false;
            res.Disabled = false;
            res.IsIncludedInDemo = true;

            Built.Clear();
            foreach (var b in built) Built.Add(b);
            Prefab = built[0].Item3;
            Skin = built[0].Item2;
            Resource = res;
            AddTo(chars, skins);
            RegisterPrestigeSkin();
            BuiltSkins = string.Join(", ", built.ConvertAll(b => $"{b.Item1.Key} {b.Item1.SkinId}"));
            ModLog.Info($"{Texts.Name} added: CharacterId {Ids.CharacterId}, skins {string.Join(", ", built.ConvertAll(b => $"{b.Item1.Key} {b.Item1.SkinId}"))}, initial spell {res.InitialSpell}, " +
                        $"prestige spell {res.InitialPrestigeSpell}. Every co-op player needs this mod.");
            return true;
        }
        catch (Exception ex)
        {
            _failed = true;
            ModLog.Error($"Could not create the Hourglass Mage: {ex}");
            return false;
        }
        finally
        {
            _building = false;
        }
    }

    /// <summary>
    /// Horatio's own emotes in two of the eight slots (Stefan's ChatGPT stickers): slot 1 (the laugh) and slot 7 (the
    /// delighted one). The other slots keep the donor's (Eugenie's) until there is art for them. A fresh container, so
    /// the donor's emotes are never touched.
    /// </summary>
    private static void SetEmotes(CharacterResource res)
    {
        var own = new (int slot, string file)[] { (1, "EmoteHappy.png"), (7, "EmoteExcited.png") };
        var src = res.EmoteContainer?.emotes;
        if (src == null) return;
        var list = new Il2CppList.List<EmoteData>();
        int replaced = 0;
        for (int i = 0; i < src.Count; i++)
        {
            var e = src[i];
            if (e == null) continue;
            var icon = e.Icon;
            foreach (var (slot, file) in own)
                if ((int)e.Emote == slot && TextureFiles.Sprite(file) is { } s) { icon = s; replaced++; }
            list.Add(new EmoteData { Emote = e.Emote, Icon = icon });
        }
        res.EmoteContainer = new EmoteContainer { emotes = list };
        ModLog.Info($"Emotes: {replaced} of {list.Count} are Horatio's own.");
    }

    private static GameObject BuildPrefab(GameObject donor, SkinInfo info)
    {
        // An inactive holder keeps the template asleep (no Awake/OnEnable, never spawned itself); copies made from it
        // by Netcode are active as usual.
        var holder = new GameObject("HourglassMage_PrefabHolder_" + info.Key);
        holder.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(holder);
        holder.hideFlags = HideFlags.HideAndDontSave;
        var go = UnityEngine.Object.Instantiate(donor, holder.transform);
        go.name = info.PrefabName;
        var body = ModelAssets.FindBody(go);
        if (body == null) ModLog.Error("The gameplay prefab has no body renderer; the Hourglass Mage looks like Eugenie in runs.");
        else ModelAssets.ApplyModel(body, "gameplay prefab " + info.Key, info);
        var no = go.GetComponent<NetworkObject>();
        no.GlobalObjectIdHash = Ids.Fnv1a(info.HashSeed); // re-checked against the game's prefabs in NetworkSetup
        return go;
    }

    /// <summary>Appends the resources to the game's lists if they are missing (the lists can be reloaded).</summary>
    public static void AddTo(Il2CppList.List<CharacterResource>? chars, Il2CppList.List<CharacterSkinResource>? skins)
    {
        if (Resource == null || Skin == null) return;
        if (chars != null && !Contains(chars, Resource)) chars.Add(Resource);
        if (skins != null)
            foreach (var b in Built)
                if (!Contains(skins, b.Resource))
                    skins.Add(b.Resource);
    }

    private static bool Contains<T>(Il2CppList.List<T> list, T item) where T : UnityEngine.Object
    {
        foreach (var x in list)
            if (x != null && x.Pointer == item.Pointer)
                return true;
        return false;
    }

    /// <summary>
    /// 0.8.20: the Cuckoo Clock is Horatio's prestige skin. The game keeps the prestige skins in two static sets: the
    /// one on SkinIdExtensions decides the starting spell (CharacterResource.GetInitialSpell: InitialPrestigeSpell for a
    /// prestige skin) and the select screen's spell panel; the one on CharacterSkinResource answers IsPrestigeSkin.
    /// </summary>
    private static void RegisterPrestigeSkin()
    {
        if (!IsOurSkin(Ids.CuckooSkinId)) return;
        try
        {
            var id = (SkinId)Ids.CuckooSkinId;
            var a = SkinIdExtensions.PrestigeSkins;
            if (a != null && !a.Contains(id)) a.Add(id);
            var b = CharacterSkinResource.PrestigeSkins;
            if (b != null && !b.Contains(id)) b.Add(id);
            ModLog.Info($"Skin {Ids.CuckooSkinId} registered as {Texts.Name}'s prestige skin (starts with {(SpellType)SkinUnlocks.PrestigeSpell}).");
        }
        catch (Exception ex)
        {
            ModLog.Error($"Could not register the prestige skin: {ex}");
        }
    }

    public static bool IsOurs(CharacterResource? r) => r != null && (int)r.Id == Ids.CharacterId;
}

/// <summary>
/// The repositories load their lists from Resources the first time they are asked. Each patch runs after the game's
/// own method (so the list exists), adds the Hourglass Mage, and fixes up the value the caller gets.
/// </summary>
[HarmonyPatch]
internal static class RepositoryPatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(CharacterResourceRepository), nameof(CharacterResourceRepository.Get), new Type[0])]
    private static void GetAll(Il2CppList.List<CharacterResource> __result)
    {
        if (CharacterSetup.Ensure()) CharacterSetup.AddTo(__result, CharacterSkinResourceRepository.CharacterSkinResources);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(CharacterResourceRepository), nameof(CharacterResourceRepository.GetWithoutTestCharacter))]
    private static void GetWithoutTest(Il2CppList.List<CharacterResource> __result)
    {
        if (CharacterSetup.Ensure()) CharacterSetup.AddTo(__result, null);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(CharacterResourceRepository), nameof(CharacterResourceRepository.Get), typeof(CharacterId))]
    private static void GetOne(CharacterId character, ref CharacterResource __result)
    {
        if (__result != null || (int)character != Ids.CharacterId) return;
        if (CharacterSetup.Ensure()) __result = CharacterSetup.Resource!;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(CharacterSkinResourceRepository), nameof(CharacterSkinResourceRepository.Get), new Type[0])]
    private static void GetAllSkins(Il2CppList.List<CharacterSkinResource> __result)
    {
        if (CharacterSetup.Ensure()) CharacterSetup.AddTo(null, __result);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(CharacterSkinResourceRepository), nameof(CharacterSkinResourceRepository.Get), typeof(SkinId))]
    private static void GetOneSkin(SkinId skinId, ref CharacterSkinResource __result)
    {
        if (__result != null || !Skins.IsOurs((int)skinId)) return;
        if (CharacterSetup.Ensure()) __result = CharacterSetup.SkinResource((int)skinId)!;
    }
}
