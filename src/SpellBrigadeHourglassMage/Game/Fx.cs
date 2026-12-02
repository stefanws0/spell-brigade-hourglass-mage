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
        if (tex != null) m.SetTexture(Props.Id("_MainTex"), tex); // Material.mainTexture is stripped from the game build
        if (m.HasProperty(Props.Id("_Color"))) m.SetColor(Props.Id("_Color"), color);
        if (m.HasProperty(Props.Id("_BaseColor"))) m.SetColor(Props.Id("_BaseColor"), color);
        m.renderQueue = queue;
        return m;
    }

    private static Shader? _particleUnlit;
    private static bool _searchedParticleUnlit;

    /// <summary>
    /// 0.8.12: a soft, LDR, alpha-blended card material for small glowing parts (the candle flame). URP's own
    /// Particles/Unlit shader, set up as transparent alpha blending, so every camera draws it the same: the select
    /// screen's UI camera drew the HDR MagicGlow and UI/Default copies black, and the lobby's bloom blew the HDR one up
    /// into a disc. Colours stay at or under 1, so bloom never picks them up. Falls back to <see cref="TexturedMaterial"/>.
    /// </summary>
    public static Material? GlowCardMaterial(string name, Texture2D? tex, Color color, int queue, bool clip = true)
    {
        if (!_searchedParticleUnlit)
        {
            _searchedParticleUnlit = true;
            _particleUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            ModLog.Info(_particleUnlit != null ? "Glow cards use 'Universal Render Pipeline/Particles/Unlit'." : "URP Particles/Unlit not in the build; glow cards use the UI shader.");
        }

        if (_particleUnlit == null) return TexturedMaterial(name, tex, Clamp(color), queue);
        var m = new Material(_particleUnlit) { name = name };
        m.hideFlags = HideFlags.HideAndDontSave;
        if (tex != null)
        {
            if (m.HasProperty(Props.Id("_BaseMap"))) m.SetTexture(Props.Id("_BaseMap"), tex);
            if (m.HasProperty(Props.Id("_MainTex"))) m.SetTexture(Props.Id("_MainTex"), tex);
        }

        // transparent, alpha blended, no depth write, both faces
        if (m.HasProperty(Props.Id("_Surface"))) m.SetFloat(Props.Id("_Surface"), 1f);
        if (m.HasProperty(Props.Id("_Blend"))) m.SetFloat(Props.Id("_Blend"), 0f);
        if (m.HasProperty(Props.Id("_SrcBlend"))) m.SetFloat(Props.Id("_SrcBlend"), (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (m.HasProperty(Props.Id("_DstBlend"))) m.SetFloat(Props.Id("_DstBlend"), (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty(Props.Id("_ZWrite"))) m.SetFloat(Props.Id("_ZWrite"), 0f);
        if (m.HasProperty(Props.Id("_Cull"))) m.SetFloat(Props.Id("_Cull"), 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        // 0.8.13: the texture's near-transparent border showed as a faint box round the flame in game: clip it.
        // 0.8.18: not for the flame's halo, whose tint is mostly transparent: the clip drew a hard ring round it.
        if (clip)
        {
            if (m.HasProperty(Props.Id("_AlphaClip"))) m.SetFloat(Props.Id("_AlphaClip"), 1f);
            if (m.HasProperty(Props.Id("_Cutoff"))) m.SetFloat(Props.Id("_Cutoff"), 0.05f);
            m.EnableKeyword("_ALPHATEST_ON");
        }
        m.renderQueue = queue;
        SetColor(m, Clamp(color));
        return m;
    }

    /// <summary>LDR: no channel over 1, so no bloom pass picks the colour up.</summary>
    public static Color Clamp(Color c) => new(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(c.a));

    public static void SetColor(Material? m, Color c)
    {
        if (m == null) return;
        if (m.HasProperty(Props.Id("_Color"))) m.SetColor(Props.Id("_Color"), c);
        if (m.HasProperty(Props.Id("_BaseColor"))) m.SetColor(Props.Id("_BaseColor"), c);
    }

    /// <summary>
    /// The material of every particle the mod spawns: our own soft grain (Grain.png) with the plain alpha-blend shader.
    /// 0.2.0–0.4.0 borrowed the game's 'sparks' material, which rendered nothing on our particle systems (the game's
    /// effect shaders expect extra per-particle data that only their own particle systems supply).
    /// </summary>
    public static Material? ParticleMaterial()
    {
        if (_particleMaterial != null || _searchedParticle) return _particleMaterial;
        _searchedParticle = true;
        _particleMaterial = TexturedMaterial("HourglassMage_Grain", TextureFiles.Texture("Grain.png"), Color.white, 3010);
        ModLog.Info($"Particles use the mod's own grain material ({(_particleMaterial != null ? "ok" : "MISSING")}).");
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
