namespace SpellBrigadeHourglassMage.Spell;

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
            look = ElementLook.For(v);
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
