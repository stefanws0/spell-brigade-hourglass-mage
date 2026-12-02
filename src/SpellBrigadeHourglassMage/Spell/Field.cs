namespace SpellBrigadeHourglassMage.Spell;

using SpellBrigadeHourglassMage.Game;
using UnityEngine;

/// <summary>
/// The magic inside a frame (the watch face, the cog's hole), copying how vanilla does it:
///  * Swirl: the Sawblade's energy core, SawBlade_Core_Default ("Shader Graphs/MagicCone": a V-gradient mask times a
///    noise scrolling along V at _Speed -1.5, between _Color2 and the HDR _Color1, emission (4.9, 3.3, 0)), on a flat
///    swirl mesh laid out like the Sawblade's VfxSwirl (u round, v outer → inner). The swirl turns by moving u.
///  * Dice: the Dice's own material ("Shader Graphs/Dice": an opaque painted surface whose emission map glows with the
///    HDR _Emission_Color (3.48, 2.44, 0), plus a fresnel noise), with a white emission map: a solid glowing face.
///  * DiceSwirl (default): the Dice face with the Swirl drawn over it (<see cref="Overlay"/>) at about half strength.
/// Both are clones of the game's materials found in memory; a see-through yellow stands in until they load.
/// </summary>
internal static class Field
{
    public const string DiceName = "Dice_Default";

    public static Material? Create(string name, int queue)
    {
        if (SpellConfig.FieldStyle.Value != FieldStyleMode.Swirl)
        {
            var dice = SpellMaterials.FindByName(DiceName);
            if (dice != null)
            {
                var m = new Material(dice) { name = "HourglassMage_" + name };
                if (!SpellMaterials.Supported(m, name))
                {
                    UnityEngine.Object.Destroy(m);
                    return SpellMaterials.Energy(name, SpellMaterials.CoreName, queue, out _);
                }

                m.hideFlags = HideFlags.HideAndDontSave;
                if (m.HasProperty(Props.Id("_Color_Texture"))) m.SetTexture(Props.Id("_Color_Texture"), Texture2D.blackTexture);
                if (m.HasProperty(Props.Id("_Emission_texture"))) m.SetTexture(Props.Id("_Emission_texture"), Texture2D.whiteTexture);
                m.renderQueue = queue;
                return m;
            }
        }

        return SpellMaterials.Energy(name, SpellMaterials.CoreName, queue, out _);
    }

    /// <summary>The swirl drawn over a Dice face (DiceSwirl), or null for the other styles.</summary>
    public static Material? Overlay(string name, int queue) =>
        SpellConfig.FieldStyle.Value == FieldStyleMode.DiceSwirl ? SpellMaterials.Energy(name, SpellMaterials.CoreName, queue, out _) : null;

    /// <summary>The overlay's strength against the face.</summary>
    public const float OverlayFade = 0.5f;

    /// <summary>The swirl (an energy material) in explicit HDR colours, like a vanilla Sawblade_Swirl_* (_Color1/_Color2).</summary>
    public static void SetSwirl(Material? m, Rgb c1, Rgb c2, float bright, float fade)
    {
        if (m == null) return;
        if (m.HasProperty(Props.Id("_Emission_Color")))
        {
            Set(m, (c1.Normalized().R, c1.Normalized().G, c1.Normalized().B), bright, fade);
            return;
        }

        SpellMaterials.SetEnergy(m, new Color(c1.R, c1.G, c1.B, 1f), new Color(c2.R, c2.G, c2.B, 1f), bright, fade);
    }

    /// <summary>Colour and brightness (1 = normal) of a field made by <see cref="Create"/>.</summary>
    public static void Set(Material? m, (float R, float G, float B) c, float bright, float fade)
    {
        if (m == null) return;
        if (m.HasProperty(Props.Id("_Emission_Color")))
        {
            // Dice-style face: emission about 1.3x at normal brightness. 0.7.19 used the pips' 3.5x over the WHOLE face and
            // the in-game captures clipped: Dark (0.44, 0, 1) became pure magenta ("pink watches"), Ice and Fire white.
            // keep every channel at or below ~1: two clipped channels change the hue (Acid's (0.78, 1, 0.07) at 1.8x
            // read plain yellow in the 0.7.21 captures). Brightness above 1 goes to the hot centre glow instead.
            float k = 0.95f * fade * (0.85f + 0.15f * Mathf.Min(bright, 2f));
            // no blue cut (0.7.20 self-test: the old x0.3 on blue turned Dark (0.44, 0, 1) magenta and Ice/Lightning green)
            m.SetColor(Props.Id("_Emission_Color"), new Color(c.R * k, c.G * k, c.B * k, 0f));
            return;
        }

        var c1 = new Color(c.R * 2f, c.G * 1.3f, c.B * 0.5f, 1f);   // the core's bright end, like _Color1 (2, 1.1, 0)
        var c2 = new Color(c.R, c.G, c.B, 1f);                    // its base, like _Color2 (1, 0.81, 0)
        SpellMaterials.SetEnergy(m, c1, c2, bright, fade);
    }
}
