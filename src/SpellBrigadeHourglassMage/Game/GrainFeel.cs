namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

/// <summary>
/// Last Grain's sounds, screen shake and rumble (0.8.0). Sounds are the game's own FMOD events, picked at runtime
/// from the loaded banks by the words in the Feel.*Sound settings (or a full "event:/..." path), like the Dash mod's
/// FmodSound; the resolved paths are logged once. Shake and rumble only ever happen for your own bubble; other
/// players' bubbles play their sounds at half volume. Anything FMOD-related that fails just stays silent.
/// </summary>
internal static class GrainFeel
{
    private static readonly Dictionary<string, string?> Resolved = new(StringComparer.Ordinal);
    private static List<string>? _events;
    private static bool _broken;
    private static FMOD.Studio.EventInstance _snapshot;
    private static bool _snapshotOn;

    public static void Activation(Vector3 pos, bool local) => Play(ModConfig.SoundActivation.Value, pos, local, "activation");

    public static void Tick(Vector3 pos, bool local, bool final) =>
        Play(final ? ModConfig.SoundFinalTick.Value : ModConfig.SoundTick.Value, pos, local, final ? "final tick" : "tick", final ? null : "final");

    public static void End(Vector3 pos, bool local) => Play(ModConfig.SoundEnd.Value, pos, local, "end");

    /// <summary>0.9.29: the cheat-death save's cue (your own only): a cracking sound, a hard shake and a rumble.</summary>
    public static void Save(Vector3 pos)
    {
        Play(ModConfig.SoundSave.Value, pos, true, "save");
        Shake(1.2f, 12f, 0.45f, pos, true);
        Rumble(0.9f, 0.4f, true);
    }

    /// <summary>The game's own camera shake (CameraShaker.StartScreenShake), for your own bubble only.</summary>
    public static void Shake(float amplitude, float frequency, float duration, Vector3 at, bool local)
    {
        if (!local || !ModConfig.FeelShake.Value) return;
        try
        {
            var cs = Singleton<CameraShaker>.Instance;
            if (cs != null) cs.StartScreenShake(amplitude, frequency, duration, at);
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("grain-shake", $"Last Grain: screen shake unavailable ({ex.Message}).");
        }
    }

    /// <summary>The game's controller rumble (HapticsManager), for your own bubble only.</summary>
    public static void Rumble(float intensity, float duration, bool local)
    {
        if (!local || !ModConfig.FeelHaptics.Value) return;
        try
        {
            var hm = SingletonPersistent<HapticsManager>.Instance;
            if (hm != null) hm.StartHapticFeedback(intensity, duration);
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("grain-haptics", $"Last Grain: haptics unavailable ({ex.Message}).");
        }
    }

    /// <summary>The optional muffling snapshot while your own bubble is open.</summary>
    public static void Snapshot(bool on)
    {
        if (on == _snapshotOn || _broken) return;
        if (on && !ModConfig.FeelSnapshot.Value) return;
        try
        {
            if (on)
            {
                var path = Resolve(ModConfig.SoundSnapshot.Value, "snapshot", null, snapshot: true);
                if (path == null) return;
                _snapshot = FMODUnity.RuntimeManager.CreateInstance(path);
                _snapshot.start();
            }
            else
            {
                // 0.9.23: stop and release only a live handle, once
                if (_snapshot.isValid())
                {
                    _snapshot.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                    _snapshot.release();
                }

                _snapshot.clearHandle();
            }

            _snapshotOn = on;
        }
        catch (Exception ex)
        {
            _broken = true;
            ModLog.Warn($"Last Grain: FMOD snapshot failed ({ex.Message}); sounds are off for this session.");
        }
    }

    private static void Play(string setting, Vector3 pos, bool local, string what, string? exclude = null)
    {
        if (!ModConfig.FeelSounds.Value || _broken) return;
        if (!SpellBrigadeHourglassMage.Spell.SoundGate.Finite(pos.x, pos.y, pos.z)) return; // 0.9.23
        try
        {
            if (!FMODUnity.RuntimeManager.IsInitialized) return;
            var path = Resolve(setting, what, exclude, snapshot: false);
            if (path == null) return;
            if (local)
            {
                FMODUnity.RuntimeManager.PlayOneShot(path, pos);
                return;
            }

            // someone else's bubble: the same sound at half volume
            var inst = FMODUnity.RuntimeManager.CreateInstance(path);
            inst.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(pos));
            inst.setVolume(0.5f);
            inst.start();
            inst.release();
        }
        catch (Exception ex)
        {
            _broken = true;
            ModLog.Warn($"Last Grain: FMOD sound '{what}' failed ({ex.Message}); sounds are off for this session.");
        }
    }

    /// <summary>A full "event:/" or "snapshot:/" path as given, else the first event whose path holds every word.</summary>
    private static string? Resolve(string setting, string what, string? exclude, bool snapshot)
    {
        var key = setting + "|" + exclude;
        if (Resolved.TryGetValue(key, out var known)) return known;
        string? path = null;
        var s = setting.Trim();
        if (s.StartsWith("event:/", StringComparison.OrdinalIgnoreCase) || s.StartsWith("snapshot:/", StringComparison.OrdinalIgnoreCase)) path = s;
        else if (s.Length > 0)
        {
            var words = s.ToLowerInvariant().Split(new[] { ' ', '_', '/', ',' }, StringSplitOptions.RemoveEmptyEntries);
            path = Events().FirstOrDefault(e =>
            {
                var l = e.ToLowerInvariant();
                if (snapshot != l.StartsWith("snapshot:")) return false;
                if (exclude != null && l.Contains(exclude)) return false;
                return words.All(w => l.Contains(w));
            });
        }

        Resolved[key] = path;
        ModLog.Info(path != null
            ? $"Last Grain sound '{what}': {path} (from '{setting}')."
            : $"Last Grain sound '{what}': nothing in the game's banks matches '{setting}' ({Events().Count} events); silent.");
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
            ModLog.Warn($"Last Grain: listing FMOD events failed ({ex.Message}).");
        }

        _events.Sort(StringComparer.Ordinal);
        return _events;
    }

    // separate method so a missing FMOD interop assembly surfaces inside the caller's try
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
