namespace SpellBrigadeHourglassMage.Spell;

/// <summary>
/// 0.9.23 (Stefan: with Lightning + Air the cog's ticks fired no Lightning): the Elements mod's pairs (105-115:
/// Earth or Air with one of the game's five elements, and Earth + Air) weren't in the tick procs' table, so a wound of
/// such an element fired nothing at all. Their two halves, as the Elements mod numbers them (pure, tested).
/// </summary>
public static class ModPairs
{
    public const int Earth = 101, EarthDouble = 102, Air = 103, AirDouble = 104;

    /// <summary>The two halves of a mod pair (Earth/Air first), or null for anything else.</summary>
    public static (int First, int Second)? Halves(int element) => element switch
    {
        105 => (Earth, 1),
        106 => (Earth, 3),
        107 => (Earth, 6),
        108 => (Earth, 10),
        109 => (Earth, 15),
        110 => (Air, 1),
        111 => (Air, 3),
        112 => (Air, 6),
        113 => (Air, 10),
        114 => (Air, 15),
        115 => (Earth, Air),
        _ => null,
    };

    /// <summary>Has Lightning in it (a vanilla Lightning element or a mod pair with Lightning).</summary>
    public static bool HasLightning(int element) =>
        element is 3 or 4 or 5 or 9 or 14 or 18 || Halves(element) is { } h && (h.First == 3 || h.Second == 3);

    /// <summary>0.9.32: makes an Air lift (Air, Air + Air, an Air pair, Earth + Air).</summary>
    public static bool HasAir(int element) =>
        element is Air or AirDouble || Halves(element) is { } h && (h.First == Air || h.Second == Air);

    /// <summary>Makes Earth cracks (Earth, Earth + Earth, an Earth pair, Earth + Air).</summary>
    public static bool HasEarth(int element) =>
        element is Earth or EarthDouble || Halves(element) is { } h && (h.First == Earth || h.Second == Earth);
}
