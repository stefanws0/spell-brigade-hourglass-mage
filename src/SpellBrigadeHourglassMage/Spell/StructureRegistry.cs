namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

/// <summary>
/// 0.9.32 (perf, the friend's laptop should host): the objective statues (PetrifiedEnemy) and breakable structures
/// (BreakableProp) as they switch on, kept in our own list. Finding them by type walked every loaded object (210k-360k,
/// about 4 ms; a dropped frame on a slower machine) once a second. Each keeps its health container, looked up once.
/// </summary>
internal static class StructureRegistry
{
    public sealed class Entry
    {
        public Behaviour Owner = null!;
        public HealthContainer? Health;
        public bool Petrified;
    }

    private static readonly Dictionary<IntPtr, Entry> Known = new();
    private static int _hooks;

    /// <summary>True when both hooks are on (otherwise the old search runs).</summary>
    public static bool Hooked => _hooks == 2;

    public static IEnumerable<Entry> All => Known.Values;

    public static void Install(Harmony harmony)
    {
        Patch(harmony, typeof(PetrifiedEnemy), nameof(PetrifiedOnEnable));
        Patch(harmony, typeof(BreakableProp), nameof(PropOnEnable));
        ModLog.Info(Hooked
            ? "Borrowed Time: statues and structures tracked as they appear (no searches by type)."
            : "Borrowed Time: statue/structure hooks missing; they are searched for once a second instead.");
    }

    private static void Patch(Harmony harmony, Type type, string postfix)
    {
        string label = type.Name + ".OnEnable";
        try
        {
            var m = type.GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
            if (m == null || !NativeCode.CanPatch(m, label, out _)) return;
            harmony.Patch(m, postfix: new HarmonyMethod(AccessTools.Method(typeof(StructureRegistry), postfix)));
            _hooks++;
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {label} ({ex.Message}).");
        }
    }

    private static void PetrifiedOnEnable(PetrifiedEnemy __instance) => Add(__instance, true);

    private static void PropOnEnable(BreakableProp __instance) => Add(__instance, false);

    private static void Add(Behaviour b, bool petrified)
    {
        try
        {
            if (b == null) return;
            if (Known.Count > 4000) Prune();
            Known[b.Pointer] = new Entry { Owner = b, Petrified = petrified };
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-structures", ex, Time.realtimeSinceStartup, 30f);
        }
    }

    /// <summary>Drops the destroyed ones (called by the user of the list now and then).</summary>
    public static void Prune()
    {
        List<IntPtr>? gone = null;
        foreach (var kv in Known)
            if (kv.Value.Owner == null)
                (gone ??= new List<IntPtr>()).Add(kv.Key);
        if (gone != null)
            foreach (var k in gone)
                Known.Remove(k);
    }
}
