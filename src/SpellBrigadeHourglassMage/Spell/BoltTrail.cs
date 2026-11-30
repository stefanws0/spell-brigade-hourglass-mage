namespace SpellBrigadeHourglassMage.Spell;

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
                }
            }

            if (sparks != null)
            {
                var s = UObject.Instantiate(sparks, holder.transform, false);
                s.name = "Sparks";
                s.transform.localPosition = Vector3.zero;
                Strip(s);
                foreach (var ps in s.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var em = ps.emission;
                    em.rateOverTimeMultiplier = 12f; // vanilla 5/s (Fire 6): denser behind the cog
                    // 0.9.14 (Stefan: the Sawblade's teeth throw small bits): the vanilla ring of sparks sits at 0.9 of a
                    // 2 m blade; on our cog it starts at its teeth (radius BoltSize / 2), a few more, a little smaller
                    var sh = ps.shape;
                    float lossy = Mathf.Max(0.0001f, ps.transform.lossyScale.x);
                    sh.radius = SpellConfig.BoltSize.Value / 2f / lossy;
                    var main = ps.main;
                    main.startSizeMultiplier = 0.7f;
                    em.rateOverTimeMultiplier = 18f;
                }

                if (tint)
                    foreach (var pr in s.GetComponentsInChildren<ParticleSystemRenderer>(true))
                        Tint(pr, colours.Spark);
            }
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

    private static readonly Dictionary<int, GameObject?> SparkTemplates = new();

    /// <summary>
    /// The pop's sparks as streaks: a copy of the vanilla Sawblade variant's "Ps_DespawnEffect" (stretched sparks; the
    /// build strips the renderer's stretch setters, so ours can't be made to stretch), emitting <paramref name="count"/>.
    /// False if the game's isn't reachable (the caller keeps its round sparks).
    /// </summary>
    public static bool SparkBurst(Vector3 at, ElementType element, int count)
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
            Strip(go);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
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

    private static void Tint(Renderer r, Rgb c)
    {
        var src = r.sharedMaterial;
        if (src == null) return;
        var m = new Material(src) { name = src.name + "_HourglassMage" };
        m.hideFlags = HideFlags.HideAndDontSave;
        var n = c.Normalized();
        foreach (var p in new[] { "_Color", "_color", "_BaseColor" })
            if (m.HasProperty(p))
            {
                var o = m.GetColor(p);
                float k = Mathf.Max(o.r, Mathf.Max(o.g, o.b));
                m.SetColor(p, new Color(n.R * k, n.G * k, n.B * k, o.a));
            }

        foreach (var p in new[] { "_EmissionColor", "_EmmisionColor" })
            if (m.HasProperty(p))
            {
                var o = m.GetColor(p);
                float k = Mathf.Max(o.r, Mathf.Max(o.g, o.b));
                m.SetColor(p, new Color(n.R * k, n.G * k, n.B * k, o.a));
            }

        r.sharedMaterial = m;
    }
}
