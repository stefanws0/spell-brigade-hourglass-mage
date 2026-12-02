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
    private static float _lastTick = -10f, _lastPop = -10f;

    public static void Stick(Vector3 pos)
    {
        if (!SoundGate.Allow(ref _lastTick, Time.time, 0.08f)) return; // several cogs at once (Burst): one tick
        Play(SpellConfig.SoundStick.Value, pos, "stick", "final");
    }

    private static readonly HitSoundLimiter HitLimiter = new();
    private static Vector3 _listener;
    private static bool _hasListener;
    private static int _hitsPlayed, _hitsOffered;
    private static float _hitLogAt = -1f;

    /// <summary>
    /// 0.9.32 (Stefan: back, soft and rate-limited): a cog's small hit offers its sound; <see cref="FlushHits"/> plays at
    /// most HitSoundsPerSecond of them over all cogs, the one closest to the camera first. On the host from the hit
    /// itself, on clients from the synced tick.
    /// </summary>
    public static void Hit(Vector3 pos)
    {
        if (!SpellConfig.Sounds.Value || SpellConfig.HitSoundsPerSecond.Value <= 0f || !SoundGate.Finite(pos.x, pos.y, pos.z)) return;
        float d = _hasListener ? (pos - _listener).sqrMagnitude : 0f;
        HitLimiter.Offer(pos.x, pos.y, pos.z, d, Time.time);
        _hitsOffered++;
    }

    /// <summary>0.9.32: the sounds' events looked up now (listing every FMOD event is slow), not on the first cog.</summary>
    public static void Prewarm()
    {
        if (!SpellConfig.Sounds.Value || _broken) return;
        try
        {
            if (!FMODUnity.RuntimeManager.IsInitialized) return;
            Resolve(SpellConfig.SoundStick.Value, "stick", "final");
            Resolve(SpellConfig.SoundPop.Value, "pop", null);
            Resolve(SpellConfig.SoundHit.Value, "cog hit", null);
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: FMOD warm-up failed ({ex.Message}).");
        }
    }

    /// <summary>Once a frame, late: the waiting hit sound, if its turn has come.</summary>
    public static void FlushHits()
    {
        float now = Time.time;
        if (HitLimiter.HasPending)
        {
            var cam = Camera.main;
            if (cam != null)
            {
                _listener = cam.transform.position;
                _hasListener = true;
            }

            if (HitLimiter.TryTake(now, SpellConfig.HitSoundsPerSecond.Value, out var x, out var y, out var z)
                && PlayAt(SpellConfig.SoundHit.Value, new Vector3(x, y, z), "cog hit", SpellConfig.HitSoundVolume.Value))
                _hitsPlayed++;
        }

        // the log line the self-test reads: the rate actually played (at most HitSoundsPerSecond)
        if (_hitLogAt < 0f) _hitLogAt = now + 30f;
        else if (now >= _hitLogAt)
        {
            if (_hitsOffered > 0)
                ModLog.Info($"Borrowed Time: cog hit sounds {_hitsPlayed / 30f:0.0}/s played of {_hitsOffered / 30f:0.0}/s hits (limit {SpellConfig.HitSoundsPerSecond.Value:0.#}/s, volume {SpellConfig.HitSoundVolume.Value:0.##}).");
            _hitsPlayed = _hitsOffered = 0;
            _hitLogAt = now + 30f;
        }
    }

    /// <summary>A one-shot at <paramref name="volume"/> (an event instance: PlayOneShot has no volume).</summary>
    private static bool PlayAt(string setting, Vector3 pos, string what, float volume)
    {
        if (!SpellConfig.Sounds.Value || _broken || volume <= 0f) return false;
        if (!SoundGate.Finite(pos.x, pos.y, pos.z)) return false;
        try
        {
            if (!FMODUnity.RuntimeManager.IsInitialized) return false;
            var path = Resolve(setting, what, null);
            if (path == null) return false;
            var inst = FMODUnity.RuntimeManager.CreateInstance(path);
            inst.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(pos));
            inst.setVolume(Mathf.Clamp01(volume));
            inst.start();
            inst.release();
            return true;
        }
        catch (Exception ex)
        {
            _broken = true;
            ModLog.Warn($"Borrowed Time: FMOD sound '{what}' failed ({ex.Message}); its sounds are off for this session.");
            return false;
        }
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
