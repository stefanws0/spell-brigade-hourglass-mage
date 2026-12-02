namespace SpellBrigadeHourglassMage.Game;

using UnityEngine;

/// <summary>
/// Borrowed Time's spell icons: one per slot of the game's <c>SpellIconContainer</c> (Default, the 5 elements, their
/// doubles and the 10 combinations = 21), in the game's disc-and-ring style. All 21 come from ONE master drawing
/// (Stefan's ChatGPT art), framed like the vanilla icons and recoloured per slot by tools/make_borrowed_time_icons.py,
/// so the art sits on the same pixels for every element. A missing file falls back to the slot's first element's
/// icon, then to <paramref name="fallback"/> (the host spell's icon), then to the default.
/// </summary>
internal static class SpellIcons
{
    public const string DefaultFile = "BorrowedTimeIcon.png";

    private static SpellIconContainer? _container;

    private static Sprite? Load(string slot) =>
        TextureFiles.Sprite(slot.Length == 0 ? DefaultFile : $"BorrowedTimeIcon_{slot}.png");

    /// <summary>A container for Borrowed Time, built once; null when even the default icon is missing.</summary>
    public static SpellIconContainer? Container(SpellIconContainer? fallback = null)
    {
        if (_container != null) return _container;
        var def = Load("");
        if (def == null) return null;
        var f = fallback;
        Sprite Pick(string slot, Sprite? single, Sprite? old) => Load(slot) ?? single ?? old ?? def;
        Sprite fire = Pick("Fire", null, f?.FireIcon), ice = Pick("Ice", null, f?.IceIcon);
        Sprite light = Pick("Lightning", null, f?.LightningIcon), acid = Pick("Acid", null, f?.AcidIcon);
        Sprite dark = Pick("Dark", null, f?.DarkIcon);
        _container = new SpellIconContainer
        {
            DefaultIcon = def,
            FireIcon = fire,
            FireDoubleIcon = Pick("FireDouble", fire, f?.FireDoubleIcon),
            FireLightningIcon = Pick("FireLightning", fire, f?.FireLightningIcon),
            FireIceIcon = Pick("FireIce", fire, f?.FireIceIcon),
            LightningIcon = light,
            LightningDoubleIcon = Pick("LightningDouble", light, f?.LightningDoubleIcon),
            AcidIcon = acid,
            AcidDoubleIcon = Pick("AcidDouble", acid, f?.AcidDoubleIcon),
            AcidFireIcon = Pick("AcidFire", acid, f?.AcidFireIcon),
            AcidLightningIcon = Pick("AcidLightning", acid, f?.AcidLightningIcon),
            AcidIceIcon = Pick("AcidIce", acid, f?.AcidIceIcon),
            AcidDarkIcon = Pick("AcidDark", acid, f?.AcidDarkIcon),
            IceIcon = ice,
            IceDoubleIcon = Pick("IceDouble", ice, f?.IceDoubleIcon),
            IceLightningIcon = Pick("IceLightning", ice, f?.IceLightningIcon),
            DarkIcon = dark,
            DarkDoubleIcon = Pick("DarkDouble", dark, f?.DarkDoubleIcon),
            DarkFireIcon = Pick("DarkFire", dark, f?.DarkFireIcon),
            DarkLightningIcon = Pick("DarkLightning", dark, f?.DarkLightningIcon),
            DarkIceIcon = Pick("DarkIce", dark, f?.DarkIceIcon),
        };
        return _container;
    }
}
