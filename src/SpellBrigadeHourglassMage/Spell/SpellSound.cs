namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

/// <summary>
/// Borrowed Time's sounds: the game's own FMOD events, picked from the loaded banks by the words in the
/// BorrowedTime.Sound* settings (or a full "event:/..." path), like the Dash mod's FmodSound. The resolved paths are
/// logged once. Tick sounds are rate-limited (several watches tick at once). Anything FMOD-related that fails stays silent.
/// </summary>
internal static class SpellSound
{
    private static readonly Dictionary<string, string?> Resolved = new(StringComparer.Ordinal);
    private static List<string>? _events;
    private static bool _broken;
    private static float _lastTick = -10f;

    public static void Pin(Vector3 pos) => Play(SpellConfig.SoundPin.Value, pos, "pin");

    public static void Hit(Vector3 pos) => Play(SpellConfig.SoundHit.Value, pos, "bolt hit");

    public static void Burst(Vector3 pos) => Play(SpellConfig.SoundBurst.Value, pos, "burst");

    /// <summary>A watch ticking; at most one tick every 0.12 s across all watches.</summary>
    public static void Tick(Vector3 pos)
    {
        float now = Time.time;
        if (now - _lastTick < 0.12f) return;
        _lastTick = now;
        Play(SpellConfig.SoundTick.Value, pos, "tick", "final");
    }

    private static void Play(string setting, Vector3 pos, string what, string? exclude = null)
    {
        if (!SpellConfig.Sounds.Value || _broken) return;
        try
        {
            var path = Resolve(setting, what, exclude);
            if (path != null) FMODUnity.RuntimeManager.PlayOneShot(path, pos);
        }
        catch (Exception ex)
        {
            _broken = true;
            ModLog.Warn($"Borrowed Time: FMOD sound '{what}' failed ({ex.Message}); its sounds are off for this session.");
        }
    }

    private static string? Resolve(string setting, string what, string? exclude)
    {
        var key = setting + "|" + exclude;
        if (Resolved.TryGetValue(key, out var known)) return known;
        string? path = null;
        var s = setting.Trim();
        if (s.StartsWith("event:/", StringComparison.OrdinalIgnoreCase)) path = s;
        else if (s.Length > 0)
        {
            var words = s.ToLowerInvariant().Split(new[] { ' ', '_', '/', ',' }, StringSplitOptions.RemoveEmptyEntries);
            path = Events().FirstOrDefault(e =>
            {
                var l = e.ToLowerInvariant();
                if (!l.StartsWith("event:")) return false;
                if (exclude != null && l.Contains(exclude)) return false;
                return words.All(w => l.Contains(w));
            });
        }

        Resolved[key] = path;
        ModLog.Info(path != null
            ? $"Borrowed Time sound '{what}': {path} (from '{setting}')."
            : $"Borrowed Time sound '{what}': nothing in the game's banks matches '{setting}' ({Events().Count} events); silent.");
        return path;
    }

    private static List<string> Events()
    {
        if (_events != null) return _events;
        _events = new List<string>();
        try
        {
            ListInto(_events);
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: listing FMOD events failed ({ex.Message}).");
        }

        _events.Sort(StringComparer.Ordinal);
        return _events;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ListInto(List<string> result)
    {
        var system = FMODUnity.RuntimeManager.StudioSystem;
        system.getBankList(out var banks);
        if (banks == null) return;
        foreach (var bank in banks)
        {
            bank.getEventList(out var descriptions);
            if (descriptions == null) continue;
            foreach (var d in descriptions)
            {
                d.getPath(out var p);
                if (!string.IsNullOrEmpty(p)) result.Add(p);
                if (result.Count >= 8000) return;
            }
        }
    }
}
