namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;

/// <summary>
/// The game's own spell materials, found in memory by name and cloned, so Borrowed Time is drawn like the other
/// attacks (see-through, yellowish, softly glowing). Read from the game data with AssetRipper (2026-11-29):
///  * <c>bell_armor_default</c>: Knelly's Bell armour, shader "Shader Graphs/MagicGlow", alpha blend, _Color
///    (1, 0.93, 0, 0.36), HDR _EmissionColor (2.67, 2.06, 0), a white _diffuse mask tinted and animated by noise.
///    Used for the clock and the cog body with a plain white mask: a translucent yellow glow fill.
///  * <c>orb_default_glow</c>: the Orb's own halo, "Shader Graphs/UniversalUnlit", additive (_Blend 2), _BaseColor
///    (1, 0.91, 0.17, 0.40), _BaseMap Default-Particle (soft round). Used as the halo under the cog.
/// When a material isn't in memory (yet) the next best is used: any MagicGlow material (the Last Grain dial's
/// template, <see cref="GameVfx"/>), then the plain unlit shader with the same colours and alpha.
/// </summary>
internal static class SpellMaterials
{
    public const string GlowName = "bell_armor_default";
    public const string HaloName = "orb_default_glow";

    /// <summary>The Sawblade's own painted gold-and-steel material ("Shader Graphs/PlantSpell", opaque, lit, texture
    /// SawBlade_default_b + emission map SawBlade_em). The cog bolt uses it with <see cref="Shapes.GearUv"/>.</summary>
    public const string SawbladeName = "SawBlade_mesh_Default";

    /// <summary>Bell's radial progress ring texture (white ring, soft edges), the game's own "timer" ring.</summary>
    public const string ProgressRingTexture = "ProgressCircle";

    private static readonly Dictionary<string, Material?> Found = new();
    private static float _nextSearch;
    private static int _logged;

    /// <summary>A clone of the game's translucent yellow MagicGlow (Bell armour) with a solid mask, tinted.</summary>
    public static Material? Glow(string name, Color tint, Color emission, int queue)
    {
        var src = Find(GlowName);
        Material? m = null;
        if (src != null)
        {
            m = new Material(src) { name = "HourglassMage_" + name };
            m.hideFlags = HideFlags.HideAndDontSave;
            if (m.HasProperty("_diffuse")) m.SetTexture("_diffuse", Texture2D.whiteTexture);
            if (m.HasProperty("_Emmision")) m.SetTexture("_Emmision", Texture2D.whiteTexture);
            m.renderQueue = queue;
        }
        else if (GameVfx.Available)
        {
            m = GameVfx.Glow(name, Texture2D.whiteTexture, tint, emission, queue);
        }

        if (m == null) return Fx.TexturedMaterial("HourglassMage_" + name, null, tint, queue);
        SetGlow(m, tint, emission, 1f);
        Log(name, src != null ? GlowName : "MagicGlow template");
        return m;
    }

    /// <summary>A clone of the Orb's own additive halo (soft round texture), tinted.</summary>
    public static Material? Halo(string name, Color tint, int queue)
    {
        var src = Find(HaloName);
        if (src == null) return Fx.TexturedMaterial("HourglassMage_" + name, TextureFiles.Texture("Grain.png"), tint, queue);
        var m = new Material(src) { name = "HourglassMage_" + name };
        m.hideFlags = HideFlags.HideAndDontSave;
        m.renderQueue = queue;
        SetColor(m, tint);
        Log(name, HaloName);
        return m;
    }

    /// <summary>A clone of the Sawblade's painted material, or a plain gold fallback when it isn't in memory.</summary>
    public static Material? Sawblade(string name, int queue)
    {
        var src = Find(SawbladeName);
        if (src == null) return Fx.TexturedMaterial("HourglassMage_" + name, null, new Color(0.95f, 0.68f, 0.16f, 1f), queue);
        var m = new Material(src) { name = "HourglassMage_" + name };
        m.hideFlags = HideFlags.HideAndDontSave;
        Log(name, SawbladeName);
        return m;
    }

    private static readonly Dictionary<string, Texture2D?> Textures = new();

    /// <summary>A game texture found in memory by name (looked up again every few seconds until found).</summary>
    public static Texture2D? GameTexture(string name)
    {
        if (Textures.TryGetValue(name, out var t) && t != null && !t.WasCollected) return t;
        if (Textures.ContainsKey(name) && Time.realtimeSinceStartup < _nextSearch) return null;
        _nextSearch = Time.realtimeSinceStartup + 5f;
        Texture2D? hit = null;
        foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Texture2D>()))
        {
            var tex = o.TryCast<Texture2D>();
            if (tex != null && tex.name == name)
            {
                hit = tex;
                break;
            }
        }

        Textures[name] = hit;
        if (hit == null) ModLog.InfoOnce("bt-tex-" + name, $"Borrowed Time: game texture '{name}' not in memory yet; using a plain ring.");
        return hit;
    }

    /// <summary>Tint, HDR glow and fade for a MagicGlow clone (alpha from _Color.a and _alpha, glow from the emission colours).</summary>
    public static void SetGlow(Material? m, Color tint, Color emission, float fade)
    {
        if (m == null) return;
        fade = Mathf.Clamp01(fade);
        var c = new Color(tint.r, tint.g, tint.b, tint.a * fade);
        SetColor(m, c);
        var e = new Color(emission.r * fade, emission.g * fade, emission.b * fade, fade);
        if (m.HasProperty("_EmmisionColor")) m.SetColor("_EmmisionColor", e);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", e);
        if (m.HasProperty("_alpha")) m.SetFloat("_alpha", fade);
    }

    public static void SetColor(Material? m, Color c)
    {
        if (m == null) return;
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
    }

    private static Material? Find(string name)
    {
        if (Found.TryGetValue(name, out var m) && m != null && !m.WasCollected) return m;
        if (Time.realtimeSinceStartup < _nextSearch && Found.ContainsKey(name)) return null;
        _nextSearch = Time.realtimeSinceStartup + 5f;
        Material? hit = null;
        foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Material>()))
        {
            var mat = o.TryCast<Material>();
            if (mat != null && mat.name == name)
            {
                hit = mat;
                break;
            }
        }

        Found[name] = hit;
        if (hit == null) ModLog.InfoOnce("bt-mat-" + name, $"Borrowed Time: game material '{name}' not in memory yet; using the fallback look.");
        return hit;
    }

    private static void Log(string what, string from)
    {
        if (_logged++ < 6) ModLog.Info($"Borrowed Time: {what} drawn with the game's '{from}' ({(from == GlowName ? "MagicGlow" : from == HaloName ? "UniversalUnlit additive" : from == SawbladeName ? "PlantSpell, painted" : "fallback")}).");
    }
}
