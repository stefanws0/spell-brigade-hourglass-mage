namespace SpellBrigadeHourglassMage.Spell;

using SpellBrigadeHourglassMage.Game;
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// <see cref="ElementLook"/> for the game's ElementType: the vanilla per-element table for the game's own elements, and
/// for anything else (Earth 101/102, Air 103/104 from the Elements mod, which postfixes the theme) the game's
/// ThemeResource.GetElementColor in a try/catch, with the Elements mod's own constants as the fallback when that throws
/// or has no colour. Each element's colours are logged once.
/// </summary>
internal static class ElementColorsGame
{
    private static readonly Dictionary<int, ElementColors> Cache = new();
    private static Dictionary<int, string>? _modNames;
    private static ThemeResource? _theme;
    private static float _nextThemeTry;

    public static ElementColors For(ElementType element)
    {
        int v = (int)element;
        if (Cache.TryGetValue(v, out var hit)) return hit;
        ElementColors look;
        bool final = true;
        if (v == ElementLook.None || ElementLook.Split(v) != null)
        {
            // the game's own Orb variant for this element first (its Glow and muzzle-flash colours), the table if not
            var orb = FromOrb(element, ElementLook.For(v).Name);
            // Fire's field (0.8.1 review): the Orb's fire glow (0.96, 0.65, 0) read like Default gold; the vanilla fire
            // Sawblade trail (8, 3.6, 0) is clearly fire: about (1, 0.45, 0.05)
            // (pure Fire and FireDouble only, 0.8.5: FireLightning and FireIce kept losing their second half)
            var split = ElementLook.Split(v);
            if (orb != null && split is { First: ElementLook.Fire, Second: ElementLook.Fire })
                orb = orb with
                {
                    // 0.8.6 (AAA notes): the field the fire Sawblade trail's (1, 0.45, 0.05), the swirl and sparks redder
                    Core1 = new Rgb(2f, 0.9f, 0.1f), Halo = new Rgb(1f, 0.45f, 0.05f), Swirl1 = new Rgb(2.5f, 0.625f, 0.075f),
                    Swirl2 = new Rgb(1.5f, 0.375f, 0.045f), Spark = new Rgb(1.5f, 0.375f, 0.045f), Trail = new Rgb(1.5f, 0.68f, 0.08f),
                };
            final = orb != null || Time.realtimeSinceStartup > 120f; // the prefabs load with the run: keep trying a while
            look = orb ?? ElementLook.For(v);
            // 0.9.3 (Stefan: Dark+Dark too pink): the DarkDouble Orb's Glow is plain white (Default-Particle), so the
            // table's single-Dark magenta was used. What the vanilla DarkDouble Orb and Sawblade show: a near-black core
            // (orb_dark_double _Core_Color 0, _BaseColor 0.22 grey), a deep purple rim (_OuterColor 0.11, 0.05, 0.23)
            // and dark violet-grey sparks (SawBlade_dots_Dark_Double 0.12, 0.10, 0.20). No theme colour anywhere.
            if (v == 16)
            {
                look = new ElementColors("DarkDouble",
                    Core1: new Rgb(0.08f, 0.04f, 0.16f), Core2: new Rgb(0.11f, 0.05f, 0.23f),
                    Swirl1: new Rgb(0.66f, 0.30f, 1.38f), Swirl2: new Rgb(0.33f, 0.15f, 0.69f),
                    Spark: new Rgb(0.36f, 0.30f, 0.60f), Halo: new Rgb(0.33f, 0.15f, 0.69f), Trail: new Rgb(0.33f, 0.15f, 0.69f));
                final = true;
                ModLog.Info("Borrowed Time: DarkDouble colours from the vanilla DarkDouble Orb/Sawblade materials (field near-black core, " +
                            "swirl/halo/trail the deep purple rim _OuterColor, sparks the Sawblade's dark dots); the trail itself is the vanilla Sawblade_Dark_double's; no ThemeResource colour.");
            }
            // combos: the vanilla combo glow as the field, the swirl from the half that differs most from it
            if (split is { } s && s.First != s.Second)
            {
                var a = For((ElementType)s.First);
                var b = For((ElementType)s.Second);
                var field = orb ?? a;
                look = ElementLook.Combo(element.ToString(), field, a, b);
                if (final) ModLog.Info($"Borrowed Time: combo {element}: field from {(orb != null ? "the vanilla combo Orb glow" : a.Name + " (no usable combo glow)")}, swirl from {ElementLook.SwirlHalf(look, a, b)}.");
            }
        }
        else
        {
            var theme = Theme(element, out bool found);
            final = found;
            look = ElementLook.For(v, theme);
        }

        if (final)
        {
            Cache[v] = look;
            ModLog.Info($"Borrowed Time: {element} ({v}) magic colours '{look.Name}': core {look.Core1}/{look.Core2}, swirl {look.Swirl1}/{look.Swirl2}, " +
                        $"sparks {look.Spark}, halo {look.Halo}, trail {look.Trail}.");
        }

        return look;
    }

    public static Color ToColor(Rgb c, float a = 1f) => new(c.R, c.G, c.B, a);

    /// <summary>
    /// Reads the vanilla Orb variant of <paramref name="element"/> (SpellConfiguration.PrefabContainer.GetPrefab): the
    /// colour of its "Glow" renderer and of its muzzle-flash particles. Null when the prefab isn't reachable.
    /// </summary>
    private static ElementColors? FromOrb(ElementType element, string name)
    {
        try
        {
            var box = CharacterInfoDisplay.GetSpellData(SpellType.Orb)?.Configuration?.PrefabContainer;
            var prefab = box != null ? box.GetPrefab(element) : null;
            if (prefab == null) return null;
            Rgb? glow = null, muzzle = null;
            string glowMat = "", muzzleMat = "";
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                var m = r != null ? r.sharedMaterial : null;
                if (m == null) continue;
                var c = m.HasProperty(Props.Id("_BaseColor")) ? m.GetColor(Props.Id("_BaseColor")) : m.HasProperty(Props.Id("_Color")) ? m.GetColor(Props.Id("_Color")) : Color.white;
                if (glow == null && r.gameObject.name == "Glow")
                {
                    glow = new Rgb(c.r, c.g, c.b);
                    glowMat = m.name;
                }
                else if (muzzle == null && m.name.IndexOf("muzzle", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    muzzle = new Rgb(c.r, c.g, c.b);
                    muzzleMat = m.name;
                }
            }

            if (glow == null || !ElementLook.Usable(glow.Value)) return null;
            ModLog.Info($"Borrowed Time: {element} colours from the game's '{prefab.name}': glow '{glowMat}' {glow}, muzzle '{muzzleMat}' {muzzle}.");
            return ElementLook.FromOrb(name, glow.Value, muzzle);
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("bt-orbcol", $"Borrowed Time: couldn't read the Orb's element prefabs ({ex.Message}); using the table.");
            return null;
        }
    }

    private static Rgb? Theme(ElementType element, out bool found)
    {
        found = false;
        try
        {
            if (_theme == null || _theme.WasCollected)
            {
                _theme = null;
                if (Time.realtimeSinceStartup < _nextThemeTry) return null;
                _nextThemeTry = Time.realtimeSinceStartup + 5f;
                foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<ThemeResource>()))
                {
                    _theme = o.TryCast<ThemeResource>();
                    if (_theme != null) break;
                }
            }

            if (_theme == null) return null;
            found = true;
            var c = _theme.GetElementColor(element);
            return new Rgb(c.r, c.g, c.b);
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("bt-theme", $"Borrowed Time: no element colour from the game's theme ({ex.Message}).");
            found = true; // don't retry every frame
            return null;
        }
    }
}
