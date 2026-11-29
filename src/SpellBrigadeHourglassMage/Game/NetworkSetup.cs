namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using HarmonyLib;
using SpellBrigadeHourglassMage.Core;
using Unity.Netcode;

/// <summary>
/// Registers the Hourglass Mage's gameplay prefab with Netcode before the game starts a host or joins one.
/// The game runs with ForceSamePrefabs, so players with and without this mod can't be in the same lobby.
/// </summary>
[HarmonyPatch]
internal static class NetworkSetup
{
    private static IntPtr _registeredOn;

    public static bool Registered(NetworkManager nm) => _registeredOn == nm.Pointer;

    /// <summary>Called every frame by the runner and right before StartHost/StartClient/StartServer.</summary>
    public static void TryRegister(string when)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || Registered(nm)) return;
        if (!CharacterSetup.Ensure() || CharacterSetup.Prefab == null) return;
        if (nm.IsListening)
            ModLog.WarnOnce("late", "The network was already running when the Hourglass Mage was registered; co-op joins may be refused until the game restarts.");
        try
        {
            ModLog.Step("NetworkSetup: AddNetworkPrefab");
            var no = CharacterSetup.Prefab.GetComponent<NetworkObject>();
            var taken = TakenHashes(nm);
            var hash = Ids.PickFreeHash(taken);
            if (hash != Ids.PrefabHash) ModLog.Warn($"Prefab hash {Ids.PrefabHash} is used by the game; using {hash} instead.");
            no.GlobalObjectIdHash = hash;
            nm.AddNetworkPrefab(CharacterSetup.Prefab);
            _registeredOn = nm.Pointer;
            ModLog.Info($"Gameplay prefab registered with Netcode ({when}), GlobalObjectIdHash {hash}, checked against {taken.Count} game prefabs. " +
                        "Every player in a co-op lobby needs this mod, or joining fails.");
        }
        catch (Exception ex)
        {
            ModLog.Error($"Could not register the gameplay prefab with Netcode: {ex}");
            _registeredOn = nm.Pointer; // don't retry every frame
        }
    }

    private static HashSet<uint> TakenHashes(NetworkManager nm)
    {
        var taken = new HashSet<uint>();
        var lists = nm.NetworkConfig?.Prefabs?.NetworkPrefabsLists;
        if (lists == null) return taken;
        foreach (var list in lists)
        {
            if (list == null || list.List == null) continue;
            foreach (var p in list.List)
            {
                if (p?.Prefab == null) continue;
                var no = p.Prefab.GetComponent<NetworkObject>();
                if (no != null) taken.Add(no.GlobalObjectIdHash);
            }
        }

        return taken;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(NetworkManager), nameof(NetworkManager.StartHost))]
    private static void BeforeHost() => TryRegister("before StartHost");

    [HarmonyPrefix]
    [HarmonyPatch(typeof(NetworkManager), nameof(NetworkManager.StartClient))]
    private static void BeforeClient() => TryRegister("before StartClient");

    [HarmonyPrefix]
    [HarmonyPatch(typeof(NetworkManager), nameof(NetworkManager.StartServer))]
    private static void BeforeServer() => TryRegister("before StartServer");
}
