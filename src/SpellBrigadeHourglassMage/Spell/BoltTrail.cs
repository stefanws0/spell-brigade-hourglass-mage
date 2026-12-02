namespace SpellBrigadeHourglassMage.Spell;

using SpellBrigadeHourglassMage.Game;
using System;
using System.Collections.Generic;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// The cog bolt's trail, taken from the game instead of drawn by the mod (Stefan: the 0.7.x sand ribbon looked cheap).
/// The host Orb has no trail of its own (its "r"/"trail" child is a static MagicTrail mesh on the core, hidden with it),
/// so the trail is the vanilla SAWBLADE's, for the cast's element: <c>SpellConfiguration.PrefabContainer.GetPrefab(element)</c>
/// of the Sawblade spell, and from it only the "Trail" TrailRenderer (MagicTrail, 0.65 s) and the "Ps_SparksLoop"
/// stretched sparks, copied under the bolt as the game set them up. Only the trail's width is changed, to 0.85x the cog.
/// Elements the Sawblade has no variant for (Earth, Air) use its Default trail with the colour of the element.
/// Copies are made once per bolt and element and switched, never rebuilt.
/// </summary>
internal static class BoltTrail
{
    private const string Prefix = "HourglassMage_BoltTrail_";
    private static readonly Dictionary<int, (GameObject? Trail, GameObject? Sparks)> Templates = new();
    private static int _logged;

    /// <summary>Shows the trail for <paramref name="element"/> under <paramref name="bolt"/> (made on first use).</summary>
    public static void Show(Transform bolt, ElementType element, ElementColors colours, Dictionary<int, GameObject> made)
    {
        int key = (int)element;
        foreach (var kv in made)
            if (kv.Value != null && kv.Key != key && kv.Value.activeSelf)
                kv.Value.SetActive(false);

        if (!made.TryGetValue(key, out var holder) || holder == null)
        {
            holder = Make(bolt, element, colours);
            made[key] = holder;
        }

        if (!holder.activeSelf) holder.SetActive(true);
        foreach (var tr in holder.GetComponentsInChildren<TrailRenderer>(true))
            tr.Clear(); // a pooled bolt: no streak from where it was last
    }

    public static void Clear(Dictionary<int, GameObject> made)
    {
        foreach (var kv in made)
            if (kv.Value != null && kv.Value.activeSelf)
                foreach (var tr in kv.Value.GetComponentsInChildren<TrailRenderer>(true))
                    tr.Clear();
    }

    public static void Hide(Dictionary<int, GameObject> made)
    {
        foreach (var kv in made)
            if (kv.Value != null && kv.Value.activeSelf)
                kv.Value.SetActive(false);
    }

    private static GameObject Make(Transform bolt, ElementType element, ElementColors colours)
    {
        var holder = new GameObject(Prefix + (int)element);
        holder.transform.SetParent(bolt, false);
        var (trail, sparks) = Template(element);
        bool tint = !ElementLook.Split((int)element).HasValue && (int)element != 0 && !colours.IsGold; // Earth, Air, ...
        try
        {
            if (trail != null)
            {
                var t = UObject.Instantiate(trail, holder.transform, false);
                t.name = "Trail";
                t.transform.localPosition = Vector3.zero;
                Strip(t);
                foreach (var tr in t.GetComponentsInChildren<TrailRenderer>(true))
                {
                    // 0.7.20 look review: the vanilla trail read faint behind the cog. Head 1.1x the cog, tapering to 0,
                    // shorter (0.40 s), alpha 1 at the head. (minVertexDistance can't be set: stripped from the build.)
                    // (the widthCurve setter is stripped from the build: start/end width instead)
                    tr.widthMultiplier = 1f;
                    tr.startWidth = 1.1f * SpellConfig.BoltSize.Value;
                    tr.endWidth = 0f;
                    tr.time = 0.40f;
                    // the colour gradient stays the game's: its setters (colorGradient, startColor, endColor) are stripped too
                    if (tint) Tint(tr, colours.Trail);
                    if (SpellConfig.SoftTrail.Value) Soften(tr, colours);
                }
            }

            if (sparks != null) CogSparks(holder.transform, element, colours, SpellConfig.BoltSize.Value * SpellConfig.BoltVisualScale.Value / 2f);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-trail", ex, Time.unscaledTime, 30f);
        }

        if (_logged++ < 10)
            ModLog.Info($"Borrowed Time: bolt trail for {element}: {(trail != null ? "Sawblade '" + trail.transform.root.name + "' Trail" : "no trail")}, " +
                        $"{(sparks != null ? "Ps_SparksLoop" : "no sparks")}{(tint ? ", tinted " + colours.Name : "")}.");
        return holder;
    }

    /// <summary>The Sawblade variant's Trail and Ps_SparksLoop for an element (its Default for elements it hasn't got).</summary>
    private static (GameObject? Trail, GameObject? Sparks) Template(ElementType element)
    {
        int key = (int)element;
        if (Templates.TryGetValue(key, out var hit)) return hit;
        (GameObject?, GameObject?) res = (null, null);
        try
        {
            var cfg = CharacterInfoDisplay.GetSpellData(SpellType.Sawblade)?.Configuration;
            var box = cfg != null ? cfg.PrefabContainer : null;
            if (box != null)
            {
                bool vanilla = key == 0 || ElementLook.Split(key).HasValue;
                GameObject? prefab = null;
                try
                {
                    prefab = box.GetPrefab(vanilla ? element : ElementType.None);
                }
                catch (Exception)
                {
                    // an element the container doesn't know
                }

                prefab ??= box.DefaultPrefab;
                if (prefab != null) res = (Find(prefab.transform, "Trail"), Find(prefab.transform, "Ps_SparksLoop"));
            }
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("bt-trail-src", $"Borrowed Time: the Sawblade's trail isn't reachable ({ex.Message}); the cog flies without one.");
        }

        Templates[key] = res;
        return res;
    }

    /// <summary>
    /// 0.9.17 (Stefan: the cog's sparks were far too big): the vanilla Sawblade's Ps_SparksLoop for the element under
    /// <paramref name="parent"/>, scaled to a cog of <paramref name="radius"/> m as the Sawblade's are to its 0.98 m
    /// blade: on the teeth, sizes x <see cref="SparkSize"/> of that ratio (the bits read small, as the buzzsaw's do),
    /// speed and noise x the ratio (they fly as far, in proportion). The copy's world scale is 1, so every number is in
    /// metres. Null when the game's isn't reachable.
    /// </summary>
    public static GameObject? CogSparks(Transform parent, ElementType element, ElementColors colours, float radius, bool mirrored = false)
    {
        var (_, sparks) = Template(element);
        if (sparks == null) return null;
        try
        {
            var s = UObject.Instantiate(sparks, parent, false);
            s.name = "Sparks";
            s.transform.localPosition = Vector3.zero;
            Strip(s);
            s.transform.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
            foreach (var ps in s.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local; // they turn with the object (FollowSpin)
            }
            FitSparks(s, radius, sparks.transform.lossyScale.x);
            bool tint = !ElementLook.Split((int)element).HasValue && (int)element != 0 && !colours.IsGold;
            if (tint)
                foreach (var pr in s.GetComponentsInChildren<ParticleSystemRenderer>(true))
                    Tint(pr, colours.Spark);
            return s;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-sparks", ex, Time.unscaledTime, 30f);
            return null;
        }
    }

    /// <summary>
    /// 0.9.18 spin check (the sparks flew straight out, not turning at all; the orbital velocity setters are stripped
    /// from the build): the sparks simulate in their own space, and their object takes the spinning body's rotation
    /// every frame, so the whole spark cloud turns with the cog.
    /// </summary>
    public static void FollowSpin(GameObject? s, Transform? spin)
    {
        if (s == null || spin == null) return;
        s.transform.rotation = spin.rotation;
    }

    /// <summary>How big the cog's sparks are against the Sawblade's, after scaling by the cog's size (0.5: half).</summary>
    public const float SparkSize = 0.5f;

    /// <summary>The vanilla Sawblade's blade radius (m), the sparks' reference.</summary>
    private const float BladeRadius = 0.98f;

    private static readonly Dictionary<IntPtr, float> SparkVanillaScale = new();
    private static readonly Dictionary<IntPtr, (float S0, float S1, float V0, float V1)> SparkVanilla = new();

    /// <summary>Sets a copied particle system's start size and speed to its vanilla range times the factors.</summary>
    private static void Scale(ParticleSystem ps, float size, float speed)
    {
        var main = ps.main;
        if (!SparkVanilla.TryGetValue(ps.Pointer, out var v))
        {
            var s = main.startSize;
            var sp = main.startSpeed;
            v = s.mode == ParticleSystemCurveMode.TwoConstants ? (s.constantMin, s.constantMax, 0f, 0f) : (s.constant, s.constant, 0f, 0f);
            v = sp.mode == ParticleSystemCurveMode.TwoConstants ? (v.S0, v.S1, sp.constantMin, sp.constantMax) : (v.S0, v.S1, sp.constant, sp.constant);
            SparkVanilla[ps.Pointer] = v;
        }

        var sz = main.startSize;
        sz.mode = ParticleSystemCurveMode.TwoConstants;
        sz.constantMin = v.S0 * size;
        sz.constantMax = v.S1 * size;
        main.startSize = sz;
        var spd = main.startSpeed;
        spd.mode = ParticleSystemCurveMode.TwoConstants;
        spd.constantMin = v.V0 * speed;
        spd.constantMax = v.V1 * speed;
        main.startSpeed = spd;
    }
    private static int _fitLogged;

    /// <summary>Re-fits copied sparks to a cog of <paramref name="radius"/> m (the stuck cog grows).</summary>
    public static void FitSparks(GameObject s, float radius, float vanillaScale = -1f)
    {
        if (s == null) return;
        if (vanillaScale > 0f) SparkVanillaScale[s.Pointer] = vanillaScale;
        else if (!SparkVanillaScale.TryGetValue(s.Pointer, out vanillaScale)) vanillaScale = 1.084f;
        // world scale 1: the copy's own scale cancels its parents'
        var p = s.transform.parent;
        float pl = p != null ? Mathf.Max(0.0001f, p.lossyScale.x) : 1f;
        // 0.9.18: mirrored (x -1) like the core and swirl on a thrown cog, so they turn with it; kept as set at creation
        float sx = s.transform.localScale.x < 0f ? -1f : 1f;
        s.transform.localScale = new Vector3(sx, 1f, 1f) / pl;
        float ratio = radius / BladeRadius;
        foreach (var ps in s.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            // 0.9.17 round 5: on a two-constant range the *Multiplier setters only rewrite the upper constant (the log
            // read 0.12-0.216), so both ends are set from the vanilla's own values
            Scale(ps, vanillaScale * ratio * SparkSize, ratio);
            if (_fitLogged++ < 6)
                ModLog.Info(FormattableString.Invariant(
                    $"Borrowed Time: sparks '{ps.gameObject.name}' fitted to a {radius:0.##} m cog: size {main.startSize.constantMin:0.###}-{main.startSize.constantMax:0.###} m, speed {main.startSpeed.constantMin:0.###}-{main.startSpeed.constantMax:0.###} m/s, world scale {ps.transform.lossyScale.x:0.###}."));
            var sh = ps.shape;
            sh.radius = radius;
            var em = ps.emission;
            em.rateOverTimeMultiplier = 10f; // vanilla 5/s on a blade that throws them from its whole 2 m rim
            try
            {
                var nz = ps.noise;
                nz.strengthMultiplier = ratio;
            }
            catch (Exception)
            {
                // a setter the build may have stripped: the noise stays the vanilla's
            }
        }
    }

    private static readonly Dictionary<int, GameObject?> SparkTemplates = new();

    /// <summary>
    /// The pop's sparks as streaks: a copy of the vanilla Sawblade variant's "Ps_DespawnEffect" (stretched sparks; the
    /// build strips the renderer's stretch setters, so ours can't be made to stretch), emitting <paramref name="count"/>.
    /// False if the game's isn't reachable (the caller keeps its round sparks).
    /// </summary>
    public static bool SparkBurst(Vector3 at, ElementType element, int count, float radius = 0.5f)
    {
        try
        {
            int key = (int)element;
            if (!SparkTemplates.TryGetValue(key, out var tpl))
            {
                var box = CharacterInfoDisplay.GetSpellData(SpellType.Sawblade)?.Configuration?.PrefabContainer;
                bool vanilla = key == 0 || ElementLook.Split(key).HasValue;
                GameObject? prefab = null;
                try
                {
                    prefab = box != null ? box.GetPrefab(vanilla ? element : ElementType.None) : null;
                }
                catch (Exception)
                {
                    // an element the container doesn't know
                }

                prefab ??= box != null ? box.DefaultPrefab : null;
                tpl = prefab != null ? Find(prefab.transform, "Ps_DespawnEffect") : null;
                SparkTemplates[key] = tpl;
            }

            if (tpl == null) return false;
            var go = UObject.Instantiate(tpl);
            go.name = "HourglassMage_PopSparks";
            go.transform.position = at;
            go.transform.localScale = Vector3.one; // 0.9.17: world units, scaled to the cog like the loop's sparks
            Strip(go);
            float ratio = radius / BladeRadius;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                Scale(ps, ratio * SparkSize, ratio);
                var sh = ps.shape;
                sh.radius = 0.2f * ratio;
                ps.Play();
                ps.Emit(count);
            }

            UObject.Destroy(go, 1.5f);
            return true;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-popsparks", ex, Time.unscaledTime, 60f);
            return false;
        }
    }

    private static GameObject? Find(Transform t, string name)
    {
        if (t.name == name) return t.gameObject;
        for (int i = 0; i < t.childCount; i++)
        {
            var f = Find(t.GetChild(i), name);
            if (f != null) return f;
        }

        return null;
    }

    /// <summary>Removes the copied scripts (the Sawblade's own trail/spell helpers expect their projectile).</summary>
    private static void Strip(GameObject go)
    {
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            if (mb != null)
                UObject.Destroy(mb);
    }

    /// <summary>
    /// 0.9.23 (Visual.SoftTrail): the streak as a soft layer: the vanilla trail's own texture (its shape) on an
    /// alpha-blended unlit material in the element's colour, LDR (bloom never picks it up), half transparent and a bit
    /// narrower, so the cog in front reads as the solid core.
    /// </summary>
    private static void Soften(TrailRenderer tr, ElementColors colours)
    {
        var src = tr.sharedMaterial;
        Texture2D? tex = null;
        if (src != null && src.HasProperty(Props.Id("_MainTex"))) tex = src.GetTexture(Props.Id("_MainTex"))?.TryCast<Texture2D>();
        var n = colours.Trail.Normalized();
        var m = SpellBrigadeHourglassMage.Game.Fx.TexturedMaterial("HourglassMage_SoftTrail", tex, new Color(n.R, n.G, n.B, 0.5f));
        if (m == null) return;
        tr.material = m;
        tr.startWidth = 0.8f * SpellConfig.BoltSize.Value;
    }

    // 0.9.32 (perf): one tinted copy per (game material, colour), not a new material per cog's sparks
    private static readonly Dictionary<(int, float, float, float), Material> Tinted = new();

    private static void Tint(Renderer r, Rgb c)
    {
        var src = r.sharedMaterial;
        if (src == null) return;
        var key = (src.GetInstanceID(), c.R, c.G, c.B);
        if (Tinted.TryGetValue(key, out var made) && made != null)
        {
            r.sharedMaterial = made;
            return;
        }

        var m = new Material(src) { name = src.name + "_HourglassMage" };
        m.hideFlags = HideFlags.HideAndDontSave;
        var n = c.Normalized();
        foreach (var p in TintColours)
            if (m.HasProperty(Props.Id(p)))
            {
                var o = m.GetColor(Props.Id(p));
                float k = Mathf.Max(o.r, Mathf.Max(o.g, o.b));
                m.SetColor(Props.Id(p), new Color(n.R * k, n.G * k, n.B * k, o.a));
            }

        foreach (var p in TintEmission)
            if (m.HasProperty(Props.Id(p)))
            {
                var o = m.GetColor(Props.Id(p));
                float k = Mathf.Max(o.r, Mathf.Max(o.g, o.b));
                m.SetColor(Props.Id(p), new Color(n.R * k, n.G * k, n.B * k, o.a));
            }

        Tinted[key] = m;
        r.sharedMaterial = m;
    }

    private static readonly string[] TintColours = { "_Color", "_color", "_BaseColor" }, TintEmission = { "_EmissionColor", "_EmmisionColor" };
}
