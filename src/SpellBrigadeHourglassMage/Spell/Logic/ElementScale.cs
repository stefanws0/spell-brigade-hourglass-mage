namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>
/// 0.9.23 (balance matrix: a few element pairs far above the rest): a per-element factor on the tick procs' strength,
/// from a "element=factor;..." setting (Wound.ElementProcScale). Pure, tested.
/// </summary>
public static class ElementScale
{
    public static Dictionary<int, float> Parse(string? text)
    {
        var map = new Dictionary<int, float>();
        if (string.IsNullOrWhiteSpace(text)) return map;
        foreach (var part in text!.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=');
            if (kv.Length != 2) continue;
            if (int.TryParse(kv[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int e) &&
                float.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && f >= 0f && f <= 5f)
                map[e] = f;
        }

        return map;
    }

    public static float For(Dictionary<int, float> map, int element) => map.TryGetValue(element, out var f) ? f : 1f;
}
