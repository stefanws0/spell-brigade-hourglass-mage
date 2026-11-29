namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The game's own ground-effect look, found in memory at runtime (nothing of the game is shipped): the MagicGlow
/// shader graph that draws the magic circles, runes, dice zones and revive ring (white masks tinted with HDR colour and
/// animated noise), cloned from one of the game's materials so its noise textures and settings come along, plus a few
/// of the game's soft circle textures by name.
/// </summary>
internal static class GameVfx
{
    public const string GlowShader = "Shader Graphs/MagicGlow";

    private static bool _searched;
    private static Material? _runeTemplate, _edgeTemplate;
    private static readonly Dictionary<string, Texture2D> Textures = new(StringComparer.Ordinal);
    private static readonly string[] WantedTextures = { "ps_circle_innerfade_light", "MagicCircleEdge", "ps_circle_soft_outline", "ps_circle_soft" };

    public static bool Available => Search() && _runeTemplate != null;

    /// <summary>Looks once per session (or until found: the materials load with the gameplay prefabs).</summary>
    private static bool Search()
    {
        if (_searched && _runeTemplate != null) return true;
        if (_searched && Time.realtimeSinceStartup < _nextTry) return false;
        _searched = true;
        _nextTry = Time.realtimeSinceStartup + 10f;
        try
        {
            ModLog.Step("GameVfx: searching the game's materials");
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Material>()))
            {
                var m = o.TryCast<Material>();
                if (m == null || m.shader == null || m.shader.name != GlowShader) continue;
                var n = m.name ?? "";
                if (_runeTemplate == null && n.StartsWith("magiccircle_rune", StringComparison.OrdinalIgnoreCase)) _runeTemplate = m;
                if (_edgeTemplate == null && n.StartsWith("magiccircle_edge", StringComparison.OrdinalIgnoreCase)) _edgeTemplate = m;
                if (_runeTemplate == null && _fallbackTemplate == null) _fallbackTemplate = m;
            }

            _runeTemplate ??= _fallbackTemplate;
            _edgeTemplate ??= _runeTemplate;
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Texture2D>()))
            {
                var t = o.TryCast<Texture2D>();
                if (t == null) continue;
                foreach (var w in WantedTextures)
                    if (t.name == w && !Textures.ContainsKey(w))
                        Textures[w] = t;
            }

            ModLog.Info(_runeTemplate != null
                ? $"Game VFX found: shader '{GlowShader}' via '{_runeTemplate.name}' / '{_edgeTemplate!.name}', textures {string.Join(", ", Textures.Keys)}."
                : $"Game VFX not found yet (no material with '{GlowShader}' in memory); the dial uses the fallback look for now.");
        }
        catch (Exception ex)
        {
            ModLog.Error($"GameVfx search failed: {ex.Message}");
        }

        return _runeTemplate != null;
    }

    private static float _nextTry;
    private static Material? _fallbackTemplate;

    /// <summary>A game texture by name; searches first (0.7.21: the first bubble asked before any search had run,
    /// got null, and drew its shockwave and flash as plain white quads: the square at Last Grain's start).</summary>
    public static Texture2D? Texture(string name)
    {
        Search();
        return Textures.TryGetValue(name, out var t) ? t : null;
    }

    /// <summary>
    /// A copy of the game's glow material showing <paramref name="mask"/> (white on transparent) tinted with an HDR
    /// <paramref name="glow"/> colour. edge = the circle-edge template (stronger glow), else the rune template.
    /// </summary>
    public static Material? Glow(string name, Texture? mask, Color tint, Color glow, int queue, bool edge = false)
    {
        var template = edge ? _edgeTemplate : _runeTemplate;
        if (template == null) return null;
        var m = new Material(template) { name = "HourglassMage_" + name };
        m.hideFlags = HideFlags.HideAndDontSave;
        if (mask != null)
        {
            if (m.HasProperty("_diffuse")) m.SetTexture("_diffuse", mask);
            if (m.HasProperty("_Emmision")) m.SetTexture("_Emmision", mask);
        }

        SetGlow(m, tint, glow, 1f);
        m.renderQueue = queue;
        return m;
    }

    /// <summary>Colour and fade: the shader takes its alpha from _Color.a and _alpha, its glow from _EmmisionColor.</summary>
    public static void SetGlow(Material? m, Color tint, Color glow, float alpha)
    {
        if (m == null) return;
        alpha = Mathf.Clamp01(alpha);
        if (m.HasProperty("_Color")) m.SetColor("_Color", new Color(tint.r, tint.g, tint.b, tint.a * alpha));
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, tint.a * alpha));
        if (m.HasProperty("_EmmisionColor")) m.SetColor("_EmmisionColor", new Color(glow.r * alpha, glow.g * alpha, glow.b * alpha, alpha));
        if (m.HasProperty("_alpha")) m.SetFloat("_alpha", alpha);
    }
}
