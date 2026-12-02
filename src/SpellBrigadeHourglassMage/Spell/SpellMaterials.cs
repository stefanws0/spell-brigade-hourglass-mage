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

    /// <summary>The Sawblade's animated energy core (MagicCone: V-gradient mask x noise scrolling along V, between _Color2
    /// (1, 0.81, 0) and _Color1 (2, 1.1, 0), HDR emission (4.9, 3.3, 0)), drawn on its VfxSwirl mesh.</summary>
    public const string CoreName = "SawBlade_Core_Default";

    /// <summary>The Sawblade's energy swirl round its rim (MagicCone, Tx_Mask_28 / Tx_Noise_36), on its VfxSwirlRim mesh.</summary>
    public const string RimSwirlName = "Sawblade_Swirl_Default";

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
            if (m.HasProperty(Props.Id("_diffuse"))) m.SetTexture(Props.Id("_diffuse"), Texture2D.whiteTexture);
            if (m.HasProperty(Props.Id("_Emmision"))) m.SetTexture(Props.Id("_Emmision"), Texture2D.whiteTexture);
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
        if (!Supported(m, name)) return Fx.TexturedMaterial("HourglassMage_" + name, TextureFiles.Texture("Grain.png"), tint, queue);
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
        if (!Supported(m, name)) return Fx.TexturedMaterial("HourglassMage_" + name, null, new Color(0.95f, 0.68f, 0.16f, 1f), queue);
        return m;
    }

    /// <summary>
    /// A clone of one of the Sawblade's energy materials (<see cref="CoreName"/>, <see cref="RimSwirlName"/>), or a
    /// see-through yellow fallback while it isn't in memory. <see cref="SetEnergy"/> tints it.
    /// </summary>
    public static Material? Energy(string name, string source, int queue, out bool fromGame)
    {
        var src = Find(source);
        fromGame = src != null;
        if (src == null) return Fx.TexturedMaterial("HourglassMage_" + name, null, new Color(1f, 0.85f, 0.2f, 0.55f), queue);
        var m = new Material(src) { name = "HourglassMage_" + name };
        m.hideFlags = HideFlags.HideAndDontSave;
        m.renderQueue = queue;
        Log(name, source);
        if (!Supported(m, name))
        {
            fromGame = false;
            return Fx.TexturedMaterial("HourglassMage_" + name, null, new Color(1f, 0.85f, 0.2f, 0.55f), queue);
        }

        return m;
    }

    /// <summary>
    /// Tints an energy clone: the two MagicCone colours (_Color1 bright, _Color2 base), its emission scaled by
    /// <paramref name="bright"/>, and the fade. On the fallback material only the colour and alpha apply.
    /// </summary>
    public static void SetEnergy(Material? m, Color c1, Color c2, float bright, float fade)
    {
        if (m == null) return;
        fade = Mathf.Clamp01(fade);
        if (m.HasProperty(Props.Id("_Color1"))) m.SetColor(Props.Id("_Color1"), new Color(c1.r * bright, c1.g * bright, c1.b * bright, 0f));
        if (m.HasProperty(Props.Id("_Color2"))) m.SetColor(Props.Id("_Color2"), new Color(c2.r * bright, c2.g * bright, c2.b * bright, 0f));
        if (m.HasProperty(Props.Id("_EmissionColor"))) m.SetColor(Props.Id("_EmissionColor"), new Color(c1.r * 2.4f * bright, c1.g * 2.4f * bright, c1.b * 2.4f * bright, 1f));
        if (m.HasProperty(Props.Id("_alpha"))) m.SetFloat(Props.Id("_alpha"), fade);
        var baseCol = new Color(c2.r, c2.g, c2.b, (m.HasProperty(Props.Id("_Color1")) ? 1f : 0.55f) * fade);
        if (m.HasProperty(Props.Id("_BaseColor"))) m.SetColor(Props.Id("_BaseColor"), baseCol);
        if (m.HasProperty(Props.Id("_Color"))) m.SetColor(Props.Id("_Color"), baseCol);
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
        if (m.HasProperty(Props.Id("_EmmisionColor"))) m.SetColor(Props.Id("_EmmisionColor"), e);
        if (m.HasProperty(Props.Id("_EmissionColor"))) m.SetColor(Props.Id("_EmissionColor"), e);
        if (m.HasProperty(Props.Id("_alpha"))) m.SetFloat(Props.Id("_alpha"), fade);
    }

    public static void SetColor(Material? m, Color c)
    {
        if (m == null) return;
        if (m.HasProperty(Props.Id("_Color"))) m.SetColor(Props.Id("_Color"), c);
        if (m.HasProperty(Props.Id("_BaseColor"))) m.SetColor(Props.Id("_BaseColor"), c);
    }

    /// <summary>A game material by name (null while it isn't in memory).</summary>
    public static Material? FindByName(string name) => Find(name);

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

    private static readonly HashSet<string> Checked = new();

    /// <summary>
    /// Logs a cloned material's shader and whether this GPU/build supports it, once per name. False = it would draw as
    /// the magenta error shader: callers fall back to the next layer.
    /// </summary>
    public static bool Supported(Material? m, string what)
    {
        if (m == null) return false;
        var sh = m.shader;
        bool ok = sh != null && sh.isSupported;
        if (Checked.Add(what))
            ModLog.Info($"Borrowed Time: material '{what}' shader '{(sh != null ? sh.name : "none")}' supported={ok}.");
        return ok;
    }

    private static void Log(string what, string from)
    {
        if (_logged++ < 6) ModLog.Info($"Borrowed Time: {what} drawn with the game's '{from}' ({(from == GlowName ? "MagicGlow" : from == HaloName ? "UniversalUnlit additive" : from == SawbladeName ? "PlantSpell, painted" : from == CoreName || from == RimSwirlName ? "MagicCone energy" : "fallback")}).");
    }
}
