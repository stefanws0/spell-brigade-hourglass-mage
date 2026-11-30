namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Reflection;

/// <summary>
/// What the Elements mod (if loaded) is doing right now, read by reflection (no reference to it): whether its Earth
/// bursts are dealing their hits (EarthBursts._bursting, true only during them).
/// </summary>
internal static class ElementsMod
{
    private static FieldInfo? _bursting;
    private static bool _looked;

    public static bool Bursting
    {
        get
        {
            if (!_looked)
            {
                _looked = true;
                try
                {
                    foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        var t = a.GetType("SpellBrigadeElements.Game.EarthBursts", false);
                        if (t == null) continue;
                        _bursting = t.GetField("_bursting", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                        break;
                    }

                    ModLog.Info(_bursting != null ? "Borrowed Time: the Elements mod's Earth bursts are recognised (no ticks or cogs from a wound's own bursts)." : "Borrowed Time: no Elements mod Earth bursts to watch.");
                }
                catch (Exception ex)
                {
                    ModLog.WarnOnce("bt-elements-burst", $"Borrowed Time: couldn't look for the Elements mod's bursts ({ex.Message}).");
                }
            }

            try
            {
                return _bursting != null && _bursting.GetValue(null) is true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
