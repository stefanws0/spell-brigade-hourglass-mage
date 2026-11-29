namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Core;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UObject = UnityEngine.Object;

/// <summary>
/// The "Last Grain" perk. Runs on every peer from the players' replicated health (no network messages): each peer
/// sees the same health, so each peer opens and closes the same bubbles. The host slows the enemies (their movement
/// is host-authoritative and replicated); every peer slows its own enemy projectiles (those are local objects).
/// </summary>
internal static class LastGrainSystem
{
    private sealed class Tracked
    {
        public readonly LastGrainState State;
        public GameplayPlayer? Player;
        public GameObject? Bubble;
        public readonly Il2CppSystem.Object Token = new();
        public readonly Membership<IntPtr> Slowed = new();
        public readonly Dictionary<IntPtr, NetworkBehaviourWithSlowDown> Refs = new();
        public bool Local;
        public bool Seen;

        public Tracked(LastGrainSettings s) => State = new LastGrainState(s);
    }

    private static readonly Dictionary<ulong, Tracked> Players = new();
    private static readonly Dictionary<IntPtr, NetworkBehaviourWithSlowDown[]> SlowablesByEnemy = new();
    private static LastGrainSettings _settings = new();
    private static Material? _bubbleMaterial;

    /// <summary>Centres (x, z) of the open bubbles, for the projectile patches.</summary>
    public static readonly List<Vector2> ActiveCenters = new();

    public static float Radius => _settings.Radius;
    public static float SpeedMultiplier => _settings.SpeedMultiplier;

    /// <summary>The local player's perk state, for the HUD marker; null if you're not playing the Hourglass Mage.</summary>
    public static LastGrainState? LocalState { get; private set; }

    public static bool IsInAnyBubble(Vector3 p)
    {
        for (int i = 0; i < ActiveCenters.Count; i++)
            if (BubbleMath.IsInside(ActiveCenters[i].x, ActiveCenters[i].y, p.x, p.z, _settings.Radius))
                return true;
        return false;
    }

    public static void Tick(float now)
    {
        _settings = ModConfig.Settings();
        ActiveCenters.Clear();
        LocalState = null;
        var mgr = GameplayPlayerManager.Instance;
        if (mgr == null || mgr.Identities == null)
        {
            ClearAll();
            return;
        }

        foreach (var t in Players.Values) t.Seen = false;
        foreach (var identity in mgr.Identities)
        {
            if (identity == null || !CharacterSetup.IsOurs(identity.Character)) continue;
            ulong id = identity.OwnerClientId;
            if (!Players.TryGetValue(id, out var t))
            {
                t = new Tracked(_settings);
                t.State.Changed += s => ModLog.Info($"Last Grain (client {id}): {s}.");
                Players[id] = t;
            }

            t.Seen = true;
            t.Player = FindPlayer(mgr, id);
            t.Local = identity.IsOwner;
            UpdateOne(t, now);
            if (t.Local) LocalState = t.State;
        }

        var gone = new List<ulong>();
        foreach (var kv in Players)
            if (!kv.Value.Seen)
                gone.Add(kv.Key);
        foreach (var id in gone)
        {
            End(Players[id]);
            Players.Remove(id);
        }
    }

    private static GameplayPlayer? FindPlayer(GameplayPlayerManager mgr, ulong clientId)
    {
        var alive = mgr.AlivePlayers;
        if (alive == null) return null;
        foreach (var p in alive)
            if (p != null && p.OwnerClientId == clientId)
                return p;
        return null;
    }

    private static void UpdateOne(Tracked t, float now)
    {
        float cur = 0f, max = 0f;
        var hc = t.Player != null ? t.Player.HealthContainer : null;
        if (hc != null)
        {
            cur = hc.CurrentHealth;
            max = hc.MaxHealth;
        }

        if (t.Local && ModConfig.DebugHotkey.Value && CtrlG()) t.State.ForceActivate(now);
        t.State.Update(cur, max, now);

        if (t.State.State != GrainState.Active || t.Player == null)
        {
            End(t);
            return;
        }

        var pos = t.Player.transform.position;
        ActiveCenters.Add(new Vector2(pos.x, pos.z));
        ShowBubble(t, pos, now);
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.IsServer) SlowEnemies(t, pos);
    }

    private static void SlowEnemies(Tracked t, Vector3 center)
    {
        var enemies = Enemy.AllEnemies;
        var inside = new List<IntPtr>();
        if (enemies != null)
        {
            foreach (var e in enemies)
            {
                if (e == null) continue;
                var p = e.transform.position;
                if (!BubbleMath.IsInside(center.x, center.z, p.x, p.z, _settings.Radius)) continue;
                foreach (var s in Slowables(e))
                {
                    if (s == null) continue;
                    inside.Add(s.Pointer);
                    t.Refs[s.Pointer] = s;
                }
            }
        }

        var (entered, left) = t.Slowed.Update(inside);
        foreach (var p in entered)
            if (t.Refs.TryGetValue(p, out var s) && s != null)
                s.AddOrUpdateSlowDownStack(t.Token, _settings.SlowFactor);
        foreach (var p in left) Unslow(t, p);
    }

    /// <summary>Movement (EnemyNavigationController) and shooting (EnemyProjectileShooter) both use the game's slow-down stacks.</summary>
    private static NetworkBehaviourWithSlowDown[] Slowables(Enemy e)
    {
        if (SlowablesByEnemy.TryGetValue(e.Pointer, out var arr)) return arr;
        var found = e.GetComponentsInChildren<NetworkBehaviourWithSlowDown>(true);
        arr = new NetworkBehaviourWithSlowDown[found.Length];
        for (int i = 0; i < found.Length; i++) arr[i] = found[i];
        if (SlowablesByEnemy.Count > 4000) SlowablesByEnemy.Clear(); // enemies come and go; pointers get reused
        SlowablesByEnemy[e.Pointer] = arr;
        return arr;
    }

    private static void Unslow(Tracked t, IntPtr p)
    {
        if (t.Refs.TryGetValue(p, out var s))
        {
            try
            {
                if (s != null) s.RemoveSlowDownStack(t.Token);
            }
            catch (Exception ex)
            {
                ModLog.ErrorThrottled("unslow", ex, Time.realtimeSinceStartup);
            }

            t.Refs.Remove(p);
        }
    }

    private static void End(Tracked t)
    {
        foreach (var p in t.Slowed.Clear()) Unslow(t, p);
        t.Refs.Clear();
        if (t.Bubble != null) t.Bubble.SetActive(false);
    }

    private static void ClearAll()
    {
        foreach (var t in Players.Values) End(t);
        Players.Clear();
        SlowablesByEnemy.Clear();
    }

    // ---------- visual ----------

    private static void ShowBubble(Tracked t, Vector3 pos, float now)
    {
        if (t.Bubble == null)
        {
            ModLog.Step("LastGrain: creating bubble");
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "HourglassMage_LastGrainBubble";
            var col = go.GetComponent<Collider>();
            if (col != null) UObject.Destroy(col);
            var mr = go.GetComponent<MeshRenderer>();
            var mat = BubbleMaterial();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            t.Bubble = go;
        }

        if (!t.Bubble.activeSelf) t.Bubble.SetActive(true);
        // a slightly flattened dome; pulses gently and shrinks in the last half second
        float remaining = t.State.ActiveRemaining(now);
        float closing = Mathf.Clamp01(remaining / 0.5f);
        float d = _settings.Radius * 2f * (0.97f + 0.03f * Mathf.Sin(now * 6f)) * closing;
        t.Bubble.transform.position = pos;
        t.Bubble.transform.localScale = new Vector3(d, d * 0.6f, d);
    }

    private static Material? BubbleMaterial()
    {
        if (_bubbleMaterial != null) return _bubbleMaterial;
        foreach (var name in new[] { "UI/Default", "Sprites/Default", "Universal Render Pipeline/Unlit" })
        {
            var sh = Shader.Find(name);
            if (sh == null) continue;
            var m = new Material(sh) { name = "HourglassMage_Bubble" };
            m.hideFlags = HideFlags.HideAndDontSave;
            var c = new Color(0.62f, 0.35f, 1f, ModConfig.BubbleOpacity.Value);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.renderQueue = 3000;
            _bubbleMaterial = m;
            ModLog.Info($"Bubble material uses shader '{name}'.");
            return m;
        }

        ModLog.WarnOnce("shader", "No usable shader for the bubble; it is drawn with the default material.");
        return null;
    }

    private static bool CtrlG()
    {
        var k = Keyboard.current;
        return k != null && (k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed) && k.gKey.wasPressedThisFrame;
    }
}
