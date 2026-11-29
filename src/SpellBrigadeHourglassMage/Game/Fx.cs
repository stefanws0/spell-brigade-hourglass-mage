namespace SpellBrigadeHourglassMage.Game;

using System;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>Shared building blocks for the perk's visuals: materials, the game's particle material, particle systems.</summary>
internal static class Fx
{
    public static readonly Color Violet = new(0.70f, 0.40f, 1f, 1f);
    public static readonly Color Gold = new(1f, 0.84f, 0.43f, 1f);

    private static Shader? _unlit;
    private static Material? _particleMaterial;
    private static bool _searchedParticle;

    /// <summary>
    /// An unlit, alpha-blended, double-sided shader that is always in the build: UGUI's own (it tints its texture with
    /// _Color and the vertex colour).
    /// </summary>
    public static Shader? Unlit()
    {
        if (_unlit != null) return _unlit;
        foreach (var name in new[] { "UI/Default", "Sprites/Default", "Universal Render Pipeline/Unlit" })
        {
            var sh = Shader.Find(name);
            if (sh == null) continue;
            ModLog.Info($"Bubble visuals use shader '{name}'.");
            return _unlit = sh;
        }

        ModLog.WarnOnce("shader", "No unlit shader found for the bubble visuals.");
        return null;
    }

    public static Material? TexturedMaterial(string name, Texture2D? tex, Color color, int queue = 3000)
    {
        var sh = Unlit();
        if (sh == null) return null;
        var m = new Material(sh) { name = name };
        m.hideFlags = HideFlags.HideAndDontSave;
        if (tex != null) m.SetTexture("_MainTex", tex); // Material.mainTexture is stripped from the game build
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        m.renderQueue = queue;
        return m;
    }

    public static void SetColor(Material? m, Color c)
    {
        if (m == null) return;
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
    }

    /// <summary>
    /// The game's own soft particle material, taken from a sparkle effect on the wizard prefab, so the sand looks like
    /// the game's other particles.
    /// </summary>
    public static Material? ParticleMaterial()
    {
        if (_particleMaterial != null || _searchedParticle) return _particleMaterial;
        _searchedParticle = true;
        var prefab = CharacterSetup.Prefab;
        if (prefab != null)
        {
            ParticleSystemRenderer? best = null;
            foreach (var r in prefab.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                if (r == null || r.sharedMaterial == null) continue;
                var n = r.gameObject.name;
                if (n.Contains("Sparks") || n.Contains("Icon") == false && best == null) best = r;
                if (n.Contains("Sparks")) break;
            }

            if (best != null)
            {
                _particleMaterial = best.sharedMaterial;
                ModLog.Info($"Sand particles use the game's material '{_particleMaterial.name}' (from {best.gameObject.name}).");
            }
        }

        if (_particleMaterial == null) _particleMaterial = TexturedMaterial("HourglassMage_Grain", null, Color.white);
        return _particleMaterial;
    }

    /// <summary>A looping particle system of drifting sand grains.</summary>
    public static ParticleSystem Sand(Transform parent, string name, float radius, float rate, float gravity, float size,
        Color color, ParticleSystemShapeType shape, float lifetime = 1.2f, float speed = 0.25f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        // a Circle shape lies in the object's XY plane; turn the object so it lies flat on the ground
        // (ShapeModule.rotation is stripped from the game build)
        if (shape == ParticleSystemShapeType.Circle) go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 1f;
        // the game build only keeps the constant forms of MinMaxCurve/MinMaxGradient
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size);
        main.startColor = new ParticleSystem.MinMaxGradient(color);
        main.gravityModifier = gravity;
        main.maxParticles = 400;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = rate;
        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = shape;
        sh.radius = radius;
        var r = go.GetComponent<ParticleSystemRenderer>();
        var mat = ParticleMaterial();
        if (r != null && mat != null) r.sharedMaterial = mat;
        return ps;
    }

    public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Material? mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var c = go.GetComponent<Collider>();
        if (c != null) UObject.Destroy(c);
        go.transform.SetParent(parent, false);
        var mr = go.GetComponent<MeshRenderer>();
        if (mat != null) mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go;
    }

    public static float EaseOutBack(float t)
    {
        t = Mathf.Clamp01(t);
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * MathF.Pow(t - 1f, 3) + c1 * MathF.Pow(t - 1f, 2);
    }
}
