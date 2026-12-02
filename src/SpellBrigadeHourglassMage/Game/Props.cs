namespace SpellBrigadeHourglassMage.Game;

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 0.9.32 (perf: the friend's laptop should host): shader property ids, looked up once. Every Material /
/// MaterialPropertyBlock call by name turns the C# string into a new game-side (il2cpp) string first; the mod made
/// thousands of those a second (cog colours, glows, scrolls), garbage for the game's collector. The int overloads take
/// the cached id and allocate nothing.
/// </summary>
internal static class Props
{
    private static readonly Dictionary<string, int> Ids = new(System.StringComparer.Ordinal);

    public static int Id(string name)
    {
        if (!Ids.TryGetValue(name, out var id))
        {
            id = Shader.PropertyToID(name);
            Ids[name] = id;
        }

        return id;
    }
}
