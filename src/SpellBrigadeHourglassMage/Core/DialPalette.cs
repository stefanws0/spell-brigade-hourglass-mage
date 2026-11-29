namespace SpellBrigadeHourglassMage.Core;

using System.Collections.Generic;

/// <summary>The dial looks Stefan chose between (docs/concepts/last-grain/options_v2), plus the 0.5/0.6 look.</summary>
public enum DialPaletteName
{
    /// <summary>A: warm gold face and rim, white-gold numerals and hands; closest to the game's Solarflare.</summary>
    SunlitGold,

    /// <summary>B: softer, browner sand and amber, more drifting sand.</summary>
    AmberSand,

    /// <summary>C: "frozen time": pale ice-blue face and rim, gold numerals and hands.</summary>
    FrozenTime,

    /// <summary>D: only the rim and the hands (with the gear); no face, ticks or numerals.</summary>
    Minimal,

    /// <summary>E: a swirl of sand turning backwards over a barely visible dial.</summary>
    SandVortex,

    /// <summary>The 0.5.0-0.6.2 look: violet face and rim with bright gold marks (strong glow).</summary>
    Classic,
}

/// <summary>An RGBA colour without Unity types (HDR allowed), so the palettes can be tested.</summary>
public readonly record struct Rgba(float R, float G, float B, float A = 1f)
{
    public Rgba Scale(float k) => new(R * k, G * k, B * k, A);
}

/// <summary>
/// How the dial is coloured: tint and glow (the game's MagicGlow shader: _Color and HDR _EmmisionColor) per part
/// family, an opacity per part, and the particle tint and rates. Switching looks is only a palette swap. The values
/// are the ones rendered in unity/HourglassVfx/Assets/Editor/DialOptions.cs; all but Classic keep their glow at or
/// below ~0.4 like the game's ground spells (Solarflare: no bloom blow-out).
/// </summary>
public sealed class DialPalette
{
    public DialPaletteName Name;
    public Rgba FaceTint, FaceGlow, RimTint, RimGlow, MarkTint, MarkGlow, NumTint, NumGlow, HandTint, HandGlow, SmearTint, SmearGlow;
    public float Face, Rim = 1f, Ticks = 1f, Nums = 1f, Hands = 1f, Smears = 1f, Gear = 1f;
    public float Sparkle = 1f, Orbit = 1f;
    public Rgba Particles = new(1f, 1f, 1f);

    private static Rgba C(float r, float g, float b) => new(r, g, b);

    public static DialPalette Get(DialPaletteName n) => All.TryGetValue(n, out var p) ? p : All[DialPaletteName.SunlitGold];

    public static readonly IReadOnlyDictionary<DialPaletteName, DialPalette> All = new Dictionary<DialPaletteName, DialPalette>
    {
        [DialPaletteName.SunlitGold] = new()
        {
            Name = DialPaletteName.SunlitGold,
            FaceTint = C(1f, 0.84f, 0.38f), FaceGlow = C(0.22f, 0.16f, 0.04f), Face = 0.58f,
            RimTint = C(1f, 0.86f, 0.42f), RimGlow = C(0.38f, 0.3f, 0.1f), Rim = 0.75f,
            MarkTint = C(1f, 0.93f, 0.66f), MarkGlow = C(0.3f, 0.26f, 0.14f), Ticks = 0.75f,
            NumTint = C(1f, 0.93f, 0.66f), NumGlow = C(0.3f, 0.26f, 0.14f), Nums = 0.85f,
            HandTint = C(0.88f, 0.79f, 0.48f), HandGlow = C(0.4f, 0.32f, 0.14f), Hands = 0.95f, Gear = 0.95f,
            SmearTint = C(1f, 0.8f, 0.35f), SmearGlow = C(0.2f, 0.14f, 0.04f), Smears = 0.5f,
            Sparkle = 0.6f, Orbit = 0.6f, Particles = C(0.58f, 0.49f, 0.24f),
        },
        [DialPaletteName.AmberSand] = new()
        {
            Name = DialPaletteName.AmberSand,
            FaceTint = C(0.9f, 0.64f, 0.32f), FaceGlow = C(0.16f, 0.1f, 0.03f), Face = 0.55f,
            RimTint = C(0.95f, 0.7f, 0.36f), RimGlow = C(0.28f, 0.18f, 0.06f), Rim = 0.62f,
            MarkTint = C(0.98f, 0.8f, 0.5f), MarkGlow = C(0.22f, 0.16f, 0.07f), Ticks = 0.6f,
            NumTint = C(0.98f, 0.8f, 0.5f), NumGlow = C(0.22f, 0.16f, 0.07f), Nums = 0.65f,
            HandTint = C(0.88f, 0.72f, 0.42f), HandGlow = C(0.3f, 0.22f, 0.08f), Hands = 0.85f, Gear = 0.85f,
            SmearTint = C(0.9f, 0.66f, 0.34f), SmearGlow = C(0.14f, 0.09f, 0.03f), Smears = 0.4f,
            Sparkle = 0.35f, Orbit = 1.4f, Particles = C(0.56f, 0.43f, 0.24f),
        },
        [DialPaletteName.FrozenTime] = new()
        {
            Name = DialPaletteName.FrozenTime,
            FaceTint = C(0.5f, 0.82f, 1f), FaceGlow = C(0.06f, 0.14f, 0.2f), Face = 0.52f,
            RimTint = C(0.55f, 0.86f, 1f), RimGlow = C(0.14f, 0.26f, 0.34f), Rim = 0.7f,
            MarkTint = C(0.62f, 0.9f, 1f), MarkGlow = C(0.12f, 0.22f, 0.28f), Ticks = 0.65f,
            NumTint = C(1f, 0.84f, 0.42f), NumGlow = C(0.3f, 0.22f, 0.06f), Nums = 0.85f,
            HandTint = C(0.88f, 0.76f, 0.40f), HandGlow = C(0.36f, 0.26f, 0.08f), Hands = 0.9f, Gear = 0.9f,
            SmearTint = C(0.5f, 0.82f, 1f), SmearGlow = C(0.08f, 0.16f, 0.22f), Smears = 0.4f,
            Sparkle = 0.5f, Orbit = 0.5f, Particles = C(0.40f, 0.56f, 0.65f),
        },
        [DialPaletteName.Minimal] = new()
        {
            Name = DialPaletteName.Minimal,
            Face = 0f, Ticks = 0f, Nums = 0f,
            RimTint = C(1f, 0.84f, 0.38f), RimGlow = C(0.4f, 0.3f, 0.08f), Rim = 0.85f,
            HandTint = C(0.88f, 0.76f, 0.37f), HandGlow = C(0.42f, 0.32f, 0.1f), Hands = 1f, Gear = 1f,
            SmearTint = C(1f, 0.8f, 0.35f), SmearGlow = C(0.2f, 0.14f, 0.04f), Smears = 0.45f,
            Sparkle = 0.45f, Orbit = 0.3f, Particles = C(0.58f, 0.49f, 0.24f),
        },
        [DialPaletteName.SandVortex] = new()
        {
            Name = DialPaletteName.SandVortex,
            FaceTint = C(0.95f, 0.72f, 0.34f), FaceGlow = C(0.1f, 0.06f, 0.02f), Face = 0.2f,
            RimTint = C(0.95f, 0.74f, 0.38f), RimGlow = C(0.2f, 0.14f, 0.05f), Rim = 0.3f,
            MarkTint = C(0.98f, 0.82f, 0.5f), MarkGlow = C(0.14f, 0.1f, 0.05f), Ticks = 0.2f, Nums = 0f,
            HandTint = C(0.88f, 0.74f, 0.40f), HandGlow = C(0.2f, 0.15f, 0.06f), Hands = 0.4f, Gear = 0.4f,
            SmearTint = C(0.95f, 0.74f, 0.38f), SmearGlow = C(0.1f, 0.07f, 0.02f), Smears = 0.25f,
            Sparkle = 0.9f, Orbit = 3.0f, Particles = C(0.61f, 0.46f, 0.23f),
        },
        [DialPaletteName.Classic] = new()
        {
            Name = DialPaletteName.Classic,
            FaceTint = C(0.62f, 0.35f, 1f), FaceGlow = C(0.66f, 0.21f, 1.92f), Face = 0.49f,
            RimTint = C(0.62f, 0.35f, 1f), RimGlow = C(1.1f, 0.35f, 3.2f),
            MarkTint = C(1f, 0.8f, 0.35f), MarkGlow = C(2.6f, 1.5f, 0.35f),
            NumTint = C(1f, 0.8f, 0.35f), NumGlow = C(2.6f, 1.5f, 0.35f),
            HandTint = C(1f, 0.8f, 0.35f), HandGlow = C(2.6f, 1.5f, 0.35f),
            SmearTint = C(0.62f, 0.35f, 1f), SmearGlow = C(1.1f, 0.35f, 3.2f),
        },
    };
}
