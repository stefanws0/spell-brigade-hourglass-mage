namespace SpellBrigadeHourglassMage.Game;

using System;
using SpellBrigadeHourglassMage.Core;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

/// <summary>
/// Adds the Hourglass Mage's texts to the game's string table for the selected language (checked every second, so a
/// language switch or a reloaded table gets them again). English text in every language for now.
/// </summary>
internal static class LocalizationEntries
{
    private static IntPtr _doneFor;
    private static float _next;

    public static void Tick(float now)
    {
        if (now < _next) return;
        _next = now + 1f;
        try
        {
            var init = LocalizationSettings.InitializationOperation;
            if (!init.IsDone) return;
            var db = LocalizationSettings.StringDatabase;
            if (db == null) return;
            ModLog.StepOnce("loc", "Localization: GetTable");
            var table = db.GetTable(Texts.Table, null);
            if (table == null || table.Pointer == _doneFor) return;
            int added = 0;
            foreach (var (key, text) in Texts.Entries(ModConfig.Settings()))
            {
                var e = table.GetEntry(key);
                if (e == null)
                {
                    table.AddEntry(key, text);
                    added++;
                }
                else e.Value = text;
            }

            _doneFor = table.Pointer;
            ModLog.Info($"Localization: {added} texts added to '{Texts.Table}' ({table.LocaleIdentifier.Code}).");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("loc", ex, now, 30f);
        }
    }
}
