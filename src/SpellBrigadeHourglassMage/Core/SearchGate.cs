namespace SpellBrigadeHourglassMage.Core;

using System.Collections.Generic;

/// <summary>
/// 0.9.32 (perf, the friend's laptop should host): a search by type walks every loaded object (210k-360k, about 4 ms,
/// a dropped frame on a slower machine). A search that finds nothing is no longer repeated every few seconds for the
/// rest of the run: per key, at most <see cref="Tries"/> searches per scene (at once, then after
/// <see cref="Waits"/>; things that load with the run's first prefabs are caught), then none until the scene changes.
/// Pure, tested.
/// </summary>
public sealed class SearchGate
{
    public const int Tries = 3;
    public static readonly float[] Waits = { 10f, 30f };

    private sealed class State
    {
        public int Scene;
        public int Count;
        public float NextAt;
    }

    private readonly Dictionary<string, State> _keys = new(System.StringComparer.Ordinal);

    /// <summary>True when a search for <paramref name="key"/> may run now (and counts it).</summary>
    public bool Allow(string key, int scene, float now)
    {
        if (!_keys.TryGetValue(key, out var s))
        {
            s = new State { Scene = scene };
            _keys[key] = s;
        }
        else if (s.Scene != scene)
        {
            s.Scene = scene;
            s.Count = 0;
            s.NextAt = 0f;
        }

        if (s.Count >= Tries || now < s.NextAt) return false;
        s.NextAt = now + (s.Count < Waits.Length ? Waits[s.Count] : float.MaxValue);
        s.Count++;
        return true;
    }
}
