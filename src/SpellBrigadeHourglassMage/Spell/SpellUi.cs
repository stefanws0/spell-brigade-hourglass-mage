namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SpellBrigadeHourglassMage.Core;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

/// <summary>
/// Where players read about Borrowed Time:
///  * character select: Horatio's signature-spell panel shows a copy of the host spell's SpellData with Borrowed
///    Time's name, description and icon (a postfix on <c>CharacterInfoDisplay.Display</c>);
///  * in a run, while you play Horatio: the host spell's name and description in the string table read "Borrowed
///    Time" (HUD, store upgrade cards), and go back to the game's text when you don't.
/// The spell's in-run icons (HUD, store) are swapped per player by <see cref="SpellIconHook"/>.
/// </summary>
internal static class SpellUi
{
    public const string IconFile = "BorrowedTimeIcon.png";
    private const string Label = "CharacterInfoDisplay.Display(CharacterId, SkinId)";

    private static SpellData? _data;
    private static IntPtr _table;
    private static string? _hostTitleKey, _hostDescKey;
    private static string? _origTitle, _origDesc;
    private static bool _overridden;
    private static float _next;

    public static void Install(Harmony harmony)
    {
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var method = typeof(CharacterInfoDisplay).GetMethod(nameof(CharacterInfoDisplay.Display), flags, null,
                new[] { typeof(CharacterId), typeof(SkinId) }, null);
            if (method == null || !NativeCode.CanPatch(method, Label, out var why))
            {
                ModLog.Warn($"Borrowed Time: not patching {Label}; the select screen shows the host spell's name.");
                return;
            }

            harmony.Patch(method, postfix: new HarmonyMethod(AccessTools.Method(typeof(SpellUi), nameof(DisplayPostfix))));
            ModLog.Step($"Borrowed Time: patched {Label} ({why})");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {Label}: {ex.Message}");
        }
    }

    private static void DisplayPostfix(CharacterInfoDisplay __instance, CharacterId characterId, SkinId selectedSkin)
    {
        if ((int)characterId != Ids.CharacterId || !Horatios.Active) return;
        // 0.8.20: the prestige skin starts with the Fist; the game's own panel already shows it
        if (!SkinUnlocks.HoldsBorrowedTime((int)selectedSkin)) return;
        try
        {
            var data = Data();
            var vis = __instance.spellVisualizer;
            if (data != null && vis != null) vis.SetInitialSpell(data);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-select", ex, Time.realtimeSinceStartup);
        }
    }

    /// <summary>A copy of the host spell's SpellData (and SpellConfiguration, for the icon) with Borrowed Time's texts.</summary>
    private static SpellData? Data()
    {
        if (_data != null && !_data.WasCollected) return _data;
        var host = CharacterInfoDisplay.GetSpellData(Horatios.Host);
        if (host == null) return null;
        var d = UnityEngine.Object.Instantiate(host);
        d.name = "HourglassMage_BorrowedTime";
        d.hideFlags = HideFlags.DontUnloadUnusedAsset;
        d.TitleEntry = SpellTexts.TitleKey;
        d.DescriptionEntry = SpellTexts.DescriptionKey;
        // Borrowed Time's own icons (one per element, Game/SpellIcons) on the COPY's configuration only; the host
        // spell's own configuration keeps its icons
        var icons = host.Configuration != null ? SpellIcons.Container(host.Configuration.IconContainer) : null;
        if (icons != null)
        {
            var cfg = UnityEngine.Object.Instantiate(host.Configuration);
            cfg.name = "HourglassMage_BorrowedTimeConfig";
            cfg.hideFlags = HideFlags.DontUnloadUnusedAsset;
            cfg.IconContainer = SpellIcons.Container(cfg.IconContainer);
            d.Configuration = cfg;
        }

        ModLog.Info($"Borrowed Time: select-screen spell made from {Horatios.Host} ('{host.TitleEntry}').");
        return _data = d;
    }

    /// <summary>Once a second: our texts in the table, and the host spell's texts swapped while you play Horatio.</summary>
    public static void Tick(float real)
    {
        if (real < _next || !Horatios.Active) return;
        _next = real + 1f;
        try
        {
            if (!LocalizationSettings.InitializationOperation.IsDone) return;
            var db = LocalizationSettings.StringDatabase;
            var table = db?.GetTable(Texts.Table, null);
            if (table == null) return;
            if (table.Pointer != _table)
            {
                _table = table.Pointer;
                _overridden = false;
                _origTitle = _origDesc = null;
                foreach (var (key, text) in SpellTexts.Entries(SpellConfig.Settings())) Set(table, key, text);
            }

            if (_hostTitleKey == null)
            {
                var host = CharacterInfoDisplay.GetSpellData(Horatios.Host);
                if (host == null) return;
                _hostTitleKey = host.TitleEntry;
                _hostDescKey = host.DescriptionEntry;
            }

            bool want = Horatios.LocalHoratio != null;
            if (want == _overridden) return;
            var title = table.GetEntry(_hostTitleKey);
            var desc = string.IsNullOrEmpty(_hostDescKey) ? null : table.GetEntry(_hostDescKey);
            if (title == null) return;
            if (want)
            {
                _origTitle ??= title.Value;
                if (desc != null) _origDesc ??= desc.Value;
                title.Value = SpellTexts.Name;
                if (desc != null) desc.Value = SpellTexts.Description(SpellConfig.Settings());
            }
            else
            {
                if (_origTitle != null) title.Value = _origTitle;
                if (desc != null && _origDesc != null) desc.Value = _origDesc;
            }

            _overridden = want;
            ModLog.Info($"Borrowed Time: {Horatios.Host}'s name {(want ? "now reads" : "back from")} '{SpellTexts.Name}' ({table.LocaleIdentifier.Code}).");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-loc", ex, real, 30f);
        }
    }

    /// <summary>0.9.23: the host spell's own title as the game shows it now (its original, while ours is swapped in).</summary>
    public static string? HostTitleNow()
    {
        try
        {
            if (_overridden && _origTitle != null) return _origTitle;
            if (_hostTitleKey == null) return null;
            var table = LocalizationSettings.StringDatabase?.GetTable(Texts.Table, null);
            return table?.GetEntry(_hostTitleKey)?.Value;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void Set(StringTable table, string key, string text)
    {
        var e = table.GetEntry(key);
        if (e == null) table.AddEntry(key, text);
        else e.Value = text;
    }
}
