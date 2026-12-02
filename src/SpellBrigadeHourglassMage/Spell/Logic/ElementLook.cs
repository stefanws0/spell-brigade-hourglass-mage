namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;

/// <summary>A colour as three floats (HDR allowed), so the tables can be tested without Unity.</summary>
public readonly record struct Rgb(float R, float G, float B)
{
    public float Max => Math.Max(R, Math.Max(G, B));

    public Rgb Scale(float k) => new(R * k, G * k, B * k);

    /// <summary>The same hue with its brightest channel at <paramref name="peak"/> (1 = a plain LDR colour).</summary>
    public Rgb Normalized(float peak = 1f) => Max <= 1e-5f ? new Rgb(peak, peak, peak) : Scale(peak / Max);

    public Rgb Lerp(Rgb to, float t) => new(R + (to.R - R) * t, G + (to.G - G) * t, B + (to.B - B) * t);

    public override string ToString() => FormattableString.Invariant($"({R:0.##}, {G:0.##}, {B:0.##})");
}

/// <summary>
/// The magic colours of one element, copied from the game's own per-element Sawblade (the field-shaped vanilla attack:
/// SawBlade_Core_* = MagicCone _Color1/_Color2, Sawblade_Swirl_* rim, SawBlade_Spawn_*/Spark_* particles, SawBlade_Trail_*)
/// and the Orb's per-element glow (orb_*_glow) for the halo. Dumped with AssetRipper (crawl.py) from sharedassets0.
/// </summary>
public sealed record ElementColors(string Name, Rgb Core1, Rgb Core2, Rgb Swirl1, Rgb Swirl2, Rgb Spark, Rgb Halo, Rgb Trail)
{
    /// <summary>The plain colour of the field (the core's bright end, brightest channel 1); Default is the mod's gold.</summary>
    public Rgb Base
    {
        get
        {
            // the element's own colour at its own brightness (0.8.1 review: normalising made Earth peach and Air pale);
            // HDR table colours over 1 are brought back to 1
            var h = Core1.Scale(0.5f);
            return h.Max > 1f ? h.Normalized() : h;
        }
    }

    /// <summary>The field's hot centre: the base most of the way to white (vanilla cores are near-white in the middle).</summary>
    public Rgb Hot => Base.Lerp(new Rgb(1f, 1f, 1f), 0.3f);

    public bool IsGold => Name == "Default";
}

/// <summary>
/// Which colours Borrowed Time's magic takes for an element (the game's ElementType as an int). Single elements and
/// doubles use the vanilla table; two-element slots take the field (core, halo, trail) from the FIRST element and the
/// swirl and sparks from the SECOND, like the vanilla doubles. Other values (Earth, Air from the Elements mod) build a
/// look from one colour: the game's theme colour for that element, else the fallback for Earth or Air, else gold.
/// The frames (watch case, cog body) are never recoloured; only the magic is.
/// </summary>
public static class ElementLook
{
    public const int None = 0, Fire = 1, Lightning = 3, Acid = 6, Ice = 10, Dark = 15;

    // what the Elements mod's ThemeResource.GetElementColor postfix answers for them (used when that call fails)
    public static readonly Rgb EarthFallback = new(0.69f, 0.48f, 0.24f);
    public static readonly Rgb AirFallback = new(0.62f, 0.75f, 0.54f);

    public static readonly ElementColors Gold = new("Default",
        new Rgb(2f, 1.64f, 0.6f), new Rgb(1f, 0.81f, 0f), new Rgb(2.4f, 1.7f, 0.3f), new Rgb(1f, 0.8f, 0.3f),
        new Rgb(1f, 0.86f, 0.4f), new Rgb(1f, 0.82f, 0.3f), new Rgb(0.88f, 0.70f, 0.42f));

    private static readonly Dictionary<int, ElementColors> Singles = new()
    {
        [Fire] = new("Fire", new Rgb(2.3f, 1.08f, 0.08f), new Rgb(1f, 0.43f, 0f), new Rgb(3f, 1.02f, 0f), new Rgb(4f, 1.5f, 0f),
            new Rgb(2f, 0.7f, 0f), new Rgb(0.96f, 0.65f, 0f), new Rgb(2.83f, 0.68f, 0f)),
        [Ice] = new("Ice", new Rgb(0.36f, 1.81f, 2.46f), new Rgb(0.46f, 0.8f, 1f), new Rgb(0.5f, 2.75f, 3.95f), new Rgb(0.06f, 2.83f, 3.89f),
            new Rgb(0.73f, 0.96f, 1f), new Rgb(0.49f, 0.84f, 1f), new Rgb(0.86f, 2.26f, 2.8f)),
        [Lightning] = new("Lightning", new Rgb(0f, 1.76f, 3.48f), new Rgb(0f, 0.47f, 0.93f), new Rgb(0f, 1.99f, 5.34f), new Rgb(0.33f, 1.69f, 5.34f),
            new Rgb(2.67f, 2.67f, 2.67f), new Rgb(0f, 0.63f, 1f), new Rgb(0f, 1.99f, 5.34f)),
        [Acid] = new("Acid", new Rgb(0.75f, 0.96f, 0f), new Rgb(0.69f, 0.89f, 0f), new Rgb(0.93f, 1.26f, 0f), new Rgb(1.49f, 1.91f, 0f),
            new Rgb(0.77f, 1.43f, 0f), new Rgb(0.46f, 0.59f, 0.04f), new Rgb(0.75f, 0.96f, 0f)),
        [Dark] = new("Dark", new Rgb(0.88f, 0f, 2f), new Rgb(0.32f, 0f, 1f), new Rgb(0.78f, 0f, 3f), new Rgb(1.39f, 0f, 2.3f),
            new Rgb(0.11f, 0f, 2f), new Rgb(0.6f, 0.37f, 0.98f), new Rgb(0.58f, 0f, 2.12f)),
    };

    /// <summary>Two-element and double slots (the game's ElementType values) as (first, second) single elements.</summary>
    private static readonly Dictionary<int, (int First, int Second)> Pairs = new()
    {
        [Fire] = (Fire, Fire), [2] = (Fire, Fire), [Lightning] = (Lightning, Lightning), [4] = (Lightning, Lightning),
        [5] = (Fire, Lightning), [Acid] = (Acid, Acid), [7] = (Acid, Acid), [8] = (Acid, Fire), [9] = (Acid, Lightning),
        [Ice] = (Ice, Ice), [11] = (Ice, Ice), [12] = (Fire, Ice), [13] = (Acid, Ice), [14] = (Ice, Lightning),
        [Dark] = (Dark, Dark), [16] = (Dark, Dark), [17] = (Dark, Fire), [18] = (Dark, Lightning), [19] = (Acid, Dark),
        [20] = (Dark, Ice),
    };

    /// <summary>The Elements mod's own values (its 0.4.4 table): Earth 101, EarthDouble 102, Wind (Air) 103, WindDouble 104.</summary>
    public static readonly Dictionary<int, string> ModElements = new()
    {
        [101] = "Earth", [102] = "Earth", [103] = "Air", [104] = "Air",
    };

    /// <summary>(first, second) single elements of a vanilla slot, or null for anything else (never throws).</summary>
    public static (int First, int Second)? Split(int element) => Pairs.TryGetValue(element, out var p) ? p : null;

    /// <summary>
    /// The colours for <paramref name="element"/>. <paramref name="theme"/> is the game's element colour for values
    /// outside the vanilla table (null or a grey/black "no colour" counts as none); <paramref name="kind"/> names them
    /// ("Earth", "Air") when known, for the fallbacks.
    /// </summary>
    public static ElementColors For(int element, Rgb? theme = null, string? kind = null)
    {
        if (element == None) return Gold;
        var split = Split(element);
        if (split is { } s)
        {
            var a = Singles[s.First];
            if (s.First == s.Second) return a;
            var b = Singles[s.Second];
            return a with { Name = a.Name + b.Name, Swirl1 = b.Swirl1, Swirl2 = b.Swirl2, Spark = b.Spark };
        }

        kind ??= ModElements.TryGetValue(element, out var k) ? k : null;
        if (theme is { } t && Usable(t)) return FromBase(kind ?? $"Element{element}", t);
        if (kind != null && kind.StartsWith("Earth", StringComparison.OrdinalIgnoreCase)) return FromBase(kind, EarthFallback);
        if (kind != null && kind.StartsWith("Air", StringComparison.OrdinalIgnoreCase)) return FromBase(kind, AirFallback);
        return Gold;
    }

    /// <summary>
    /// A look taken from a vanilla Orb variant (0.7.23, Stefan: "take every element's colours from the game"): its
    /// "Glow" renderer's colour is the field, swirl, halo and trail hue; its muzzle flash colour the sparks.
    /// </summary>
    public static ElementColors FromOrb(string name, Rgb glow, Rgb? muzzle)
    {
        var n = glow.Normalized();
        return new ElementColors(name, glow.Scale(2f), n.Scale(0.9f), n.Scale(2.5f), n.Scale(1.5f), (muzzle ?? glow).Normalized(1.5f), n, n.Scale(1.5f));
    }

    /// <summary>A whole look from one plain colour, scaled the way the vanilla cores are (bright end about 2.4).</summary>
    public static ElementColors FromBase(string name, Rgb c)
    {
        var n = c.Normalized();
        return new ElementColors(name, c.Scale(2f), n.Scale(0.9f), n.Scale(3f), n.Scale(3.5f), n.Scale(1.5f), n, n.Scale(1.5f));
    }

    /// <summary>
    /// A two-element combo (0.8.5, Stefan: "the combos too"): the field, halo and trail keep the vanilla combo Orb's
    /// own glow (<paramref name="field"/>; the first half's look when the game's is unusable), and the swirl and
    /// sparks take whichever half's colours differ most from that field, so neither half disappears (FireIce's glow is
    /// ice cyan: the swirl goes fire orange; IceLightning's glow is ice: the swirl goes lightning blue).
    /// </summary>
    public static ElementColors Combo(string name, ElementColors field, ElementColors first, ElementColors second)
    {
        var f = field.Base.Normalized();
        var swirl = Distance(f, first.Base.Normalized()) >= Distance(f, second.Base.Normalized()) ? first : second;
        return field with { Name = name, Swirl1 = swirl.Swirl1, Swirl2 = swirl.Swirl2, Spark = swirl.Spark };
    }

    /// <summary>Which half the combo's swirl took (for the logs and the self-test).</summary>
    public static string SwirlHalf(ElementColors look, ElementColors first, ElementColors second) =>
        look.Swirl1 == first.Swirl1 ? first.Name : look.Swirl1 == second.Swirl1 ? second.Name : "?";

    private static float Distance(Rgb a, Rgb b)
    {
        float r = a.R - b.R, g = a.G - b.G, bl = a.B - b.B;
        return r * r + g * g + bl * bl;
    }

    /// <summary>False for the "no colour" answers (black, white or grey).</summary>
    public static bool Usable(Rgb c) => c.Max > 0.05f && c.Max - Math.Min(c.R, Math.Min(c.G, c.B)) > 0.08f;
}
