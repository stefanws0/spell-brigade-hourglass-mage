namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

/// <summary>
/// Borrowed Time's sounds: the game's own FMOD events, picked from the loaded banks by the words in the
/// BorrowedTime.Sound* settings (or a full "event:/..." path), like the Dash mod's FmodSound. The resolved paths are
/// logged once. Stick ticks are rate-limited (several cogs at once). Anything FMOD-related that fails stays silent.
/// </summary>
internal static class SpellSound
{
    private static readonly Dictionary<string, string?> Resolved = new(StringComparer.Ordinal);
    private static List<string>? _events;
    private static bool _broken;
    private static float _lastTick = -10f, _lastPop = -10f, _lastHit = -10f;

    public static void Stick(Vector3 pos)
    {
        if (!SoundGate.Allow(ref _lastTick, Time.time, 0.08f)) return; // several cogs at once (Burst): one tick
        Play(SpellConfig.SoundStick.Value, pos, "stick", "final");
    }

    public static void Hit(Vector3 pos)
    {
        if (SoundGate.Allow(ref _lastHit, Time.time, 0.05f)) Play(SpellConfig.SoundHit.Value, pos, "cog hit");
    }

    /// <summary>0.9.23: at most one pop sound per 0.05 s (Chain fan-out and the Last Grain ripple pop many cogs at once).</summary>
    public static void Pop(Vector3 pos)
    {
        if (SoundGate.Allow(ref _lastPop, Time.time, 0.05f)) Play(SpellConfig.SoundPop.Value, pos, "pop");
    }

    private static void Play(string setting, Vector3 pos, string what, string? exclude = null)
    {
        if (!SpellConfig.Sounds.Value || _broken) return;
        // 0.9.23: a captured, finite world position only (never an emitter that can be despawned), and only while FMOD runs
        if (!SoundGate.Finite(pos.x, pos.y, pos.z)) return;
        try
        {
            if (!FMODUnity.RuntimeManager.IsInitialized) return;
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
