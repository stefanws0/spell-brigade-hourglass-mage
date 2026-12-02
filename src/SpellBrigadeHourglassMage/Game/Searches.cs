namespace SpellBrigadeHourglassMage.Game;

using SpellBrigadeHourglassMage.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>0.9.32: the mod's one <see cref="SearchGate"/> (searches by type: a few per scene, never on a timer for the whole run).</summary>
internal static class Searches
{
    private static readonly SearchGate Gate = new();

    public static bool Allow(string key)
    {
        int scene = 0;
        try
        {
            scene = SceneManager.GetActiveScene().handle;
        }
        catch
        {
            // no scene manager yet: one scene
        }

        return Gate.Allow(key, scene, Time.realtimeSinceStartup);
    }
}
