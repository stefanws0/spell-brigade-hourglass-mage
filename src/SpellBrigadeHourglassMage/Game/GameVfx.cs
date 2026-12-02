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
            if (m.HasProperty(Props.Id("_diffuse"))) m.SetTexture(Props.Id("_diffuse"), mask);
            if (m.HasProperty(Props.Id("_Emmision"))) m.SetTexture(Props.Id("_Emmision"), mask);
        }

        SetGlow(m, tint, glow, 1f);
        m.renderQueue = queue;
        return m;
    }

    private static readonly Dictionary<string, Material?> FoundMaterials = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Mesh?> FoundMeshes = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, float> NextLook = new(StringComparer.Ordinal);

    /// <summary>
    /// A game material in memory with shader <paramref name="shader"/> whose name starts with <paramref name="prefix"/>
    /// (0.9.0: the shrine's MagicCircle stones, its MagicCone wall). Looked for again at most every 10 s until found.
    /// </summary>
    public static Material? FindMaterial(string shader, string prefix)
    {
        string key = shader + "|" + prefix;
        if (FoundMaterials.TryGetValue(key, out var hit) && hit != null) return hit;
        if (NextLook.TryGetValue(key, out var next) && Time.realtimeSinceStartup < next) return null;
        NextLook[key] = Time.realtimeSinceStartup + 10f;
        Material? any = null;
        try
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Material>()))
            {
                var m = o.TryCast<Material>();
                if (m == null || m.shader == null || m.shader.name != shader) continue;
                if ((m.name ?? "").StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    any = m;
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("gamevfx-mat-" + key, $"GameVfx: material search for '{shader}' failed ({ex.Message}).");
        }

        FoundMaterials[key] = any;
        ModLog.Info(any != null ? $"Game VFX: '{shader}' material '{any.name}' found." : $"Game VFX: no '{shader}' material named '{prefix}*' in memory yet.");
        return any;
    }

    /// <summary>A game mesh in memory by exact name (drawn as it is: game meshes aren't readable).</summary>
    public static Mesh? FindMesh(string name)
    {
        if (FoundMeshes.TryGetValue(name, out var hit) && hit != null) return hit;
        if (NextLook.TryGetValue("mesh|" + name, out var next) && Time.realtimeSinceStartup < next) return null;
        NextLook["mesh|" + name] = Time.realtimeSinceStartup + 10f;
        Mesh? found = null;
        try
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Mesh>()))
            {
                var m = o.TryCast<Mesh>();
                if (m != null && m.name == name)
                {
                    found = m;
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("gamevfx-mesh-" + name, $"GameVfx: mesh search for '{name}' failed ({ex.Message}).");
        }

        FoundMeshes[name] = found;
        ModLog.Info(found != null ? $"Game VFX: mesh '{name}' found ({found.vertexCount} vertices)." : $"Game VFX: no mesh '{name}' in memory yet.");
        return found;
    }

    /// <summary>A game texture by exact name, found on its own (not only the few <see cref="Texture"/> knows).</summary>
    public static Texture2D? FindTexture(string name)
    {
        var t = Texture(name);
        if (t != null) return t;
        if (NextLook.TryGetValue("tex|" + name, out var next) && Time.realtimeSinceStartup < next) return null;
        NextLook["tex|" + name] = Time.realtimeSinceStartup + 10f;
        try
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Texture2D>()))
            {
                var x = o.TryCast<Texture2D>();
                if (x != null && x.name == name)
                {
                    Textures[name] = x;
                    return x;
                }
            }
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("gamevfx-tex-" + name, $"GameVfx: texture search for '{name}' failed ({ex.Message}).");
        }

        return null;
    }

    /// <summary>Colour and fade: the shader takes its alpha from _Color.a and _alpha, its glow from _EmmisionColor.</summary>
    public static void SetGlow(Material? m, Color tint, Color glow, float alpha)
    {
        if (m == null) return;
        alpha = Mathf.Clamp01(alpha);
        if (m.HasProperty(Props.Id("_Color"))) m.SetColor(Props.Id("_Color"), new Color(tint.r, tint.g, tint.b, tint.a * alpha));
        if (m.HasProperty(Props.Id("_BaseColor"))) m.SetColor(Props.Id("_BaseColor"), new Color(tint.r, tint.g, tint.b, tint.a * alpha));
        if (m.HasProperty(Props.Id("_EmmisionColor"))) m.SetColor(Props.Id("_EmmisionColor"), new Color(glow.r * alpha, glow.g * alpha, glow.b * alpha, alpha));
        if (m.HasProperty(Props.Id("_alpha"))) m.SetFloat(Props.Id("_alpha"), alpha);
    }
}
