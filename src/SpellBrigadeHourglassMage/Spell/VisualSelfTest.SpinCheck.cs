namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;

/// <summary>
/// 0.9.18 (Stefan: the effects on the cogs still turn clockwise while the cog turns counter-clockwise): the spin check.
/// On the side-by-side lineup (Lightning: its blue swirl wisps can be tracked), for the thrown and the stuck cog, each layer is shown ALONE (the painted body,
/// the core, the rim swirl, the sparks; everything else hidden), a background frame is taken with the layer hidden,
/// then 4 frames 0.05 s apart while the cogs turn at 35 % speed. Each frame minus the background is unwrapped round
/// the cog's centre (<see cref="SpinMath"/>) and the angular shift between consecutive frames found (counter-clockwise
/// positive, as seen from the game camera). Logs every step's angle and, per layer, PASS (turns with its cog's body),
/// FAIL (turns the other way) or NONE (doesn't turn). Frames are saved as spin_&lt;cog&gt;_&lt;layer&gt;_&lt;n&gt;.
/// </summary>
internal static partial class VisualSelfTest
{
    /// <summary>The cogs' spin speed factor (the spin check slows them so a step stays under the teeth's 15 degree alias).</summary>
    public static float SpinScale = 1f;

    /// <summary>The spin check hides the stuck cog's halo.</summary>
    public static bool HideHalos;

    private static readonly string[] SpinLayers = { "body", "cue", "core", "swirl", "sparks" };
    private static readonly List<(string Cog, string Layer)> SpinJobs = new();
    private static readonly Dictionary<string, float> SpinMeans = new();
    private static int _spinJob, _spinPhase;
    private static float[]? _spinBg, _spinPrev;
    private static readonly List<int> SpinSteps = new();
    private static readonly List<float> SpinRs = new();

    private static void SpinCheckBegin()
    {
        SpinJobs.Clear();
        SpinMeans.Clear();
        foreach (var cog in new[] { "thrown", "stuck" })
            foreach (var l in SpinLayers)
                SpinJobs.Add((cog, l));
        _spinJob = 0;
        _spinPhase = 0;
        SpinScale = 0.15f; // round 5: at 35 % a step reached 15-19 deg, past the 12 teeth's 15 deg alias
        HideHalos = true;
        if (_lineVanilla != null) _lineVanilla.SetActive(false);
        ModLog.Info("Visual self-test: spin check: each layer of the thrown and the stuck cog alone, 6 frames 0.03 s apart at 15 % spin.");
    }

    /// <summary>One step of the spin check; true when it's done.</summary>
    private static bool SpinCheckStep(float real)
    {
        if (_lineThrown == null || _lineStuck == null || _spinJob >= SpinJobs.Count) return SpinCheckEnd();
        var (cog, layer) = SpinJobs[_spinJob];
        bool thrown = cog == "thrown";
        var mine = thrown ? _lineThrown : _lineStuck.Visual;
        var other = thrown ? _lineStuck.Visual : _lineThrown;
        var mySparks = thrown ? _lineSparks : _lineStuck.SparksObject;
        var otherSparks = thrown ? _lineStuck.SparksObject : _lineSparks;
        Vector3 at = thrown ? _lineCentre : _lineStuck.Centre;
        float radius = thrown ? SpellConfig.BoltSize.Value * SpellConfig.BoltVisualScale.Value / 2f : _lineStuck.Radius;
        var (r0, r1) = layer switch
        {
            "body" => (0.25f, 1.02f), // with the 3 spokes (120 deg period), so the teeth's 30 deg can't alias
            "cue" => (0.68f, 0.9f), // the rivet on the rim ring
            "core" => (0.15f, 0.66f),
            "swirl" => (1.08f, 1.4f),
            _ => (0.95f, 1.7f),
        };

        other.ShowOnly("none");
        if (otherSparks != null) otherSparks.SetActive(false);
        if (_spinPhase == 0)
        {
            // the background: this cog hidden too
            mine.ShowOnly("none");
            if (mySparks != null) mySparks.SetActive(false);
            var bg = DebugCapture.CloseUpGray(_dir, null, at, radius * 1.5f);
            _spinBg = bg?.Gray;
            _spinPrev = null;
            SpinSteps.Clear();
            SpinRs.Clear();
            mine.ShowOnly(layer == "sparks" ? "none" : layer);
            if (layer == "swirl") mine.DebugSwirlBoost(2f); // a little brighter, still its own wisps
            if (mySparks != null) mySparks.SetActive(layer == "sparks");
            _spinPhase = 1;
            _waitUntil = real + 0.15f;
            return false;
        }

        var shot = DebugCapture.CloseUpGray(_dir, $"spin_{cog}_{layer}_{_spinPhase - 1}", at, radius * 1.5f);
        if (shot is { } s && _spinBg != null && _spinBg.Length == s.Gray.Length)
        {
            var diff = new float[s.Gray.Length];
            for (int i = 0; i < diff.Length; i++) diff[i] = s.Gray[i] - _spinBg[i];
            float rx = radius * s.PxPerM, ry = rx * Mathf.Max(0.2f, s.Flat);
            var ring = SpinMath.Unwrap(diff, s.W, s.H, s.W / 2f, s.H / 2f, rx, ry, r0, r1, 360, 8);
            if (_spinPrev != null)
            {
                var (shift, r) = SpinMath.BestShift(_spinPrev, ring, 360, 35);
                SpinSteps.Add(shift);
                SpinRs.Add(r);
            }

            _spinPrev = ring;
        }

        _spinPhase++;
        _waitUntil = real + 0.03f; // a step stays under the swirl's fast scroll alias
        if (_spinPhase <= 6) return false;

        // the median step (one odd frame, e.g. a slow render, doesn't swing it)
        var sorted = new List<int>(SpinSteps);
        sorted.Sort();
        float mean = sorted.Count == 0 ? 0f : sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : 0.5f * (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]);
        SpinMeans[$"{cog}.{layer}"] = mean;
        ModLog.Info(FormattableString.Invariant(
            $"Visual self-test: spin check {cog} {layer}: steps {string.Join(", ", SpinSteps)} deg (counter-clockwise +), r {string.Join(", ", SpinRs.ConvertAll(x => x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)))}; median {mean:0.0} deg/step."));
        if (layer == "swirl") mine.DebugSwirlBoost(1f);
        _spinJob++;
        _spinPhase = 0;
        _waitUntil = real + 0.05f;
        return false;
    }

    private static bool SpinCheckEnd()
    {
        var verdicts = new List<string>();
        bool pass = true;
        foreach (var cog in new[] { "thrown", "stuck" })
        {
            if (!SpinMeans.TryGetValue(cog + ".body", out var body)) continue;
            // 0.9.20 (review: only layers with features can be tracked): PASS/FAIL on the body and the rivet; the core,
            // swirl and sparks (smooth glows and random particles) are reported as information
            foreach (var l in new[] { "cue", "core", "swirl", "sparks" })
            {
                if (!SpinMeans.TryGetValue($"{cog}.{l}", out var m)) continue;
                var v = SpinMath.Verdict(body, m);
                bool counts = l == "cue";
                if (counts && v != "PASS") pass = false;
                verdicts.Add(FormattableString.Invariant($"{cog} {l} {v}{(counts ? "" : " (info)")} ({m:0.0} vs body {body:0.0})"));
            }
        }

        // thrown = stuck: both bodies must turn the same way on screen
        if (SpinMeans.TryGetValue("thrown.body", out var tb) && SpinMeans.TryGetValue("stuck.body", out var sb))
        {
            bool same = Math.Sign(tb) == Math.Sign(sb) && Math.Abs(tb) >= 1.5f && Math.Abs(sb) >= 1.5f;
            if (!same) pass = false;
            verdicts.Insert(0, FormattableString.Invariant($"bodies {(same ? "same way" : "OPPOSITE")} (thrown {tb:0.0}, stuck {sb:0.0})"));
        }

        ModLog.Info($"Visual self-test: spin check {(pass ? "PASS" : "FAIL")}: {string.Join("; ", verdicts)}.");
        SpinScale = 1f;
        HideHalos = false;
        _lineThrown?.ShowOnly(null);
        _lineStuck?.Visual.ShowOnly(null);
        if (_lineSparks != null) _lineSparks.SetActive(true);
        if (_lineStuck?.SparksObject is { } ss) ss.SetActive(true);
        if (_lineVanilla != null) _lineVanilla.SetActive(true);
        return true;
    }
}
