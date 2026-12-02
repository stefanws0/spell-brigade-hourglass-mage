namespace SpellBrigadeHourglassMage.Core;

using System.Collections.Generic;

/// <summary>Geometry of the slow bubble and the HUD marker, without Unity types.</summary>
public static class BubbleMath
{
    /// <summary>
    /// Inside test on the ground plane (X/Z). The game is seen from above and enemies stand or float at different
    /// heights, so height is ignored.
    /// </summary>
    public static bool IsInside(float cx, float cz, float px, float pz, float radius)
    {
        float dx = px - cx, dz = pz - cz;
        return dx * dx + dz * dz <= radius * radius;
    }

    /// <summary>
    /// A projectile moved from prev to cur this frame; inside the bubble it should only move speedMultiplier of that.
    /// Returns the corrected position for one axis.
    /// </summary>
    public static float Slowed(float prev, float cur, float speedMultiplier) => prev + (cur - prev) * speedMultiplier;

    /// <summary>
    /// anchoredPosition.x of a marker on the health bar for a health threshold. The bar is centred on its parent
    /// (the game's Frenzy marker sits at -155 on the 1100 px bar = 35 %).
    /// </summary>
    public static float MarkerX(float threshold, float barWidth = 1100f) => -barWidth / 2f + barWidth * threshold;
}

/// <summary>
/// Tracks which things are inside a bubble from one frame to the next, so slow-down stacks are added once on entry
/// and removed once on exit instead of every frame.
/// </summary>
public sealed class Membership<T> where T : notnull
{
    private HashSet<T> _inside = new();
    private HashSet<T> _next = new();
    private readonly List<T> _entered = new(), _left = new();

    public IReadOnlyCollection<T> Inside => _inside;

    /// <summary>
    /// Give the full set of things inside now; returns what entered and what left since the last call. 0.9.32 (perf):
    /// the two lists are reused by the next call, so use them at once.
    /// </summary>
    public (List<T> Entered, List<T> Left) Update(IEnumerable<T> insideNow)
    {
        _next.Clear();
        var entered = _entered;
        entered.Clear();
        foreach (var x in insideNow)
        {
            if (!_next.Add(x)) continue;
            if (!_inside.Contains(x)) entered.Add(x);
        }

        var left = _left;
        left.Clear();
        foreach (var x in _inside)
            if (!_next.Contains(x))
                left.Add(x);
        (_inside, _next) = (_next, _inside);
        return (entered, left);
    }

    /// <summary>Everything currently inside, and forget them (the bubble ended).</summary>
    public List<T> Clear()
    {
        var all = new List<T>(_inside);
        _inside.Clear();
        return all;
    }
}
