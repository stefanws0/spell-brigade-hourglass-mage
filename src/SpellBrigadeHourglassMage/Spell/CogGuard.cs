namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 0.9.28 (Stefan: "a quick flash of a huge cogwheel covering the screen"): after every Update, every cog of ours that
/// is drawn this frame (thrown, stuck, Last Grain's, the dial's) is checked: wider than 6 m or within 3 m of the camera
/// is logged with what it is and its scale (the first 20); one wider than 6 m is shrunk back to 6 m before it is drawn.
/// </summary>
internal static class CogGuard
{
    private static readonly List<(WeakReference<CogVisual> Cog, string Tag)> Cogs = new();
    public static int Hits { get; private set; }
    private static int _logged, _sweep;

    public static void Register(CogVisual cog, string tag)
    {
        Cogs.Add((new WeakReference<CogVisual>(cog), tag));
        if (Cogs.Count > 2048) Cogs.RemoveAll(c => !c.Cog.TryGetTarget(out var v) || v.Root == null || v.Root.WasCollected);
    }

    public static void LateCheck()
    {
        var cam = Camera.main;
        if (cam == null) return;
        var camPos = cam.transform.position;
        if (++_sweep % 300 == 0) Cogs.RemoveAll(c => !c.Cog.TryGetTarget(out var v) || v.Root == null || v.Root.WasCollected);
        foreach (var (wr, tag) in Cogs)
        {
            if (!wr.TryGetTarget(out var cog) || cog.Root == null || cog.Root.WasCollected || !cog.Root.gameObject.activeInHierarchy) continue;
            var r = cog.BodyRenderer;
            if (r == null || r.WasCollected || !r.enabled) continue;
            var b = r.bounds;
            float size = Mathf.Max(b.size.x, b.size.z);
            float dist = Vector3.Distance(camPos, b.center);
            if (!GearScale.Suspicious(size, dist)) continue;
            Hits++;
            if (_logged++ < 20)
                ModLog.Warn(FormattableString.Invariant(
                    $"Cog guard: '{Path(cog.Root)}' ({tag}) is {size:0.##} m wide, {dist:0.##} m from the camera (world scale {cog.Root.lossyScale.x:0.###}, parent {(cog.Root.parent != null ? cog.Root.parent.lossyScale.x : 1f):0.###}); shrunk to 6 m if wider."));
            if (size > 6f && !float.IsNaN(size)) cog.Root.localScale *= 6f / size; // near the camera: logged only
        }
    }

    private static string Path(Transform t)
    {
        var s = t.name;
        for (int i = 0; i < 4 && t.parent != null; i++)
        {
            t = t.parent;
            s = t.name + "/" + s;
        }

        return s;
    }
}
