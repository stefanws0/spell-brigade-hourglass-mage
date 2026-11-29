namespace SpellBrigadeHourglassMage.Game;

using UnityEngine;

/// <summary>
/// Borrowed Time's spell icons (Stefan's ChatGPT art, framed by tools/make_chatgpt_icons.py): one per element, in the
/// game's disc-and-ring style. Combination slots (Fire+Lightning, Acid+Ice, ...) show their first element's icon,
/// doubles the element's own. Anything missing falls back to <paramref name="fallback"/> (the host spell's icons).
/// </summary>
internal static class SpellIcons
{
    public const string DefaultFile = "BorrowedTimeIcon.png";

    private static SpellIconContainer? _container;

    private static Sprite? Load(string element) =>
        TextureFiles.Sprite(element.Length == 0 ? DefaultFile : $"BorrowedTimeIcon_{element}.png");

    /// <summary>A container for Borrowed Time, built once; null when even the default icon is missing.</summary>
    public static SpellIconContainer? Container(SpellIconContainer? fallback = null)
    {
        if (_container != null) return _container;
        var def = Load("");
        if (def == null) return null;
        Sprite Pick(string element, Sprite? old) => Load(element) ?? old ?? def;
        var f = fallback;
        Sprite fire = Pick("Fire", f?.FireIcon), ice = Pick("Ice", f?.IceIcon), light = Pick("Lightning", f?.LightningIcon);
        Sprite acid = Pick("Acid", f?.AcidIcon), dark = Pick("Dark", f?.DarkIcon);
        _container = new SpellIconContainer
        {
            DefaultIcon = def,
            FireIcon = fire, FireDoubleIcon = fire, FireLightningIcon = fire, FireIceIcon = fire,
            LightningIcon = light, LightningDoubleIcon = light,
            AcidIcon = acid, AcidDoubleIcon = acid, AcidFireIcon = acid, AcidLightningIcon = acid, AcidIceIcon = acid, AcidDarkIcon = acid,
            IceIcon = ice, IceDoubleIcon = ice, IceLightningIcon = ice,
            DarkIcon = dark, DarkDoubleIcon = dark, DarkFireIcon = dark, DarkLightningIcon = dark, DarkIceIcon = dark,
        };
        return _container;
    }
}
