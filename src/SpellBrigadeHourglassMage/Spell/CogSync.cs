namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// 0.9.22: the stuck cogs for clients (visual only: the wounds and their damage stay the host's). Netcode named
/// messages, as the Treasure Maps mod does: a client with this mod says hello (its protocol byte); the host then sends
/// that client the cog events (stick, pop, show flights) as they happen and a snapshot of every stuck cog (enemy
/// NetworkObjectId, element, fill, where it floats) 10 times a second. Players without the mod are never sent anything;
/// without it on the host a client's hello goes unanswered and nothing changes. Live co-op is untested.
/// </summary>
internal static class CogSync
{
    private const string HelloName = "SpellBrigadeHourglassMage.CogHello";
    private const string StateName = "SpellBrigadeHourglassMage.CogState";
    private const float SnapshotEvery = 0.1f;

    private static IntPtr _registeredPtr = IntPtr.Zero;
    private static bool _helloSent;
    private static readonly HashSet<ulong> ModClients = new();
    private static readonly List<CogEvent> Pending = new();
    private static float _nextSnapshot;
    private static int _loggedSends, _loggedReceives;

    // client side
    private static readonly CogRegistry<StuckCog> Cogs = new();
    private static readonly Dictionary<ulong, Transform> EnemyById = new();
    private static int _enemyFrame = -1;

    /// <summary>True on a client that receives the host's cogs (the host runs no wounds there).</summary>
    public static bool IsClient { get; private set; }

    // ------------------------------------------------------------------ host: what WoundSystem reports

    public static void HostStick(Enemy? enemy, ElementType element, Vector3 at)
    {
        if (enemy == null || ModClients.Count == 0) return;
        Pending.Add(new CogEvent { Kind = CogEventKind.Stick, Enemy = enemy.NetworkObjectId, Element = (ushort)(int)element, X = at.x, Y = at.y, Z = at.z });
    }

    public static void HostPop(Enemy? enemy, ElementType element, Vector3 at, float radius, bool paid, bool shake)
    {
        if (ModClients.Count == 0) return;
        Pending.Add(new CogEvent
        {
            Kind = CogEventKind.Pop, Enemy = enemy != null ? enemy.NetworkObjectId : ulong.MaxValue, Element = (ushort)(int)element,
            Flags = (byte)((paid ? 1 : 0) | (shake ? 2 : 0)), Radius = radius, X = at.x, Y = at.y, Z = at.z,
        });
    }

    /// <summary>A show-only flight: <paramref name="kind"/> 0 Chain, 1 Overkill, 2 +1 cog.</summary>
    public static void HostFlight(Vector3 from, HealthContainer? target, byte kind)
    {
        if (target == null || ModClients.Count == 0) return;
        var e = WoundSystem.EnemyOf(target);
        if (e == null) return;
        Pending.Add(new CogEvent { Kind = CogEventKind.Flight, Enemy = e.NetworkObjectId, Flags = kind, X = from.x, Y = from.y, Z = from.z });
    }

    // ------------------------------------------------------------------ every frame

    public static void Tick(float now)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null)
        {
            Reset();
            return;
        }

        var cmm = nm.CustomMessagingManager;
        if (cmm.Pointer != _registeredPtr)
        {
            Reset();
            _registeredPtr = cmm.Pointer;
            try
            {
                if (nm.IsServer) cmm.RegisterNamedMessageHandler(HelloName, new Action<ulong, FastBufferReader>(OnHello));
                else cmm.RegisterNamedMessageHandler(StateName, new Action<ulong, FastBufferReader>(OnState));
                ModLog.Info($"Borrowed Time: cog sync listening as {(nm.IsServer ? "host" : "client")}.");
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("bt-cogsync-reg", $"Borrowed Time: cog sync unavailable ({ex.Message}); clients won't see stuck cogs.");
            }
        }

        if (nm.IsServer)
        {
            IsClient = false;
            HostSend(nm, cmm, now);
            return;
        }

        IsClient = true;
        if (!_helloSent && nm.IsConnectedClient)
        {
            _helloSent = true;
            Send(cmm, HelloName, NetworkManager.ServerClientId, CogSyncCodec.Hello());
        }
    }

    private static void Reset()
    {
        _registeredPtr = IntPtr.Zero;
        _helloSent = false;
        ModClients.Clear();
        Pending.Clear();
        IsClient = false;
        foreach (var c in Cogs.Clear()) c.Vanish();
    }

    private static void HostSend(NetworkManager nm, CustomMessagingManager cmm, float now)
    {
        if (ModClients.Count == 0) return;
        if (nm.ConnectedClients != null)
            ModClients.RemoveWhere(id => !nm.ConnectedClients.ContainsKey(id));
        bool snapshot = now >= _nextSnapshot || now < _nextSnapshot - 1f;
        if (Pending.Count == 0 && !snapshot) return;
        var events = new List<CogEvent>(Pending);
        Pending.Clear();
        if (snapshot)
        {
            _nextSnapshot = now + SnapshotEvery;
            WoundSystem.Snapshot(events);
        }

        var data = CogSyncCodec.Encode(events, snapshot);
        foreach (var id in ModClients) Send(cmm, StateName, id, data);
        if (_loggedSends++ < 3) ModLog.Info($"Borrowed Time: cog sync sent {events.Count} event(s) to {ModClients.Count} client(s) ({data.Length} bytes).");
    }

    private static void OnHello(ulong sender, FastBufferReader reader)
    {
        try
        {
            var data = Read(reader);
            if (!CogSyncCodec.IsCompatibleHello(data))
            {
                ModLog.WarnOnce("bt-cogsync-proto", $"Borrowed Time: client {sender} has another cog sync protocol ({(data.Length > 0 ? data[0] : -1)}, ours {CogSyncCodec.Protocol}); it won't see stuck cogs.");
                return;
            }

            ModClients.Add(sender);
            _nextSnapshot = 0f; // a snapshot right away
            ModLog.Info($"Borrowed Time: cog sync: client {sender} has the mod; sending it the stuck cogs.");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-cogsync-hello", ex, Time.unscaledTime, 30f);
        }
    }

    // ------------------------------------------------------------------ client: show what the host says

    private static void OnState(ulong sender, FastBufferReader reader)
    {
        try
        {
            var msg = CogSyncCodec.Decode(Read(reader));
            if (msg == null)
            {
                ModLog.WarnOnce("bt-cogsync-bad", "Borrowed Time: cog sync: a message from the host couldn't be read (another version?); ignored.");
                return;
            }

            var (events, full) = msg.Value;
            if (_loggedReceives++ < 3) ModLog.Info($"Borrowed Time: cog sync received {events.Count} event(s){(full ? " (snapshot)" : "")}.");
            foreach (var e in events)
                switch (e.Kind)
                {
                    case CogEventKind.Stick: ShowStick(e); break;
                    case CogEventKind.Pop: ShowPop(e); break;
                    case CogEventKind.Flight: ShowFlight(e); break;
                }

            Cogs.Apply(events, full, Create, c => c.Vanish());
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-cogsync-state", ex, Time.unscaledTime, 30f);
        }
    }

    private static StuckCog? Create(CogEvent e)
    {
        var el = (ElementType)e.Element;
        return StuckCog.Create(null, new Vector3(e.X, e.Y, e.Z), el, ElementColorsGame.For(el));
    }

    private static void ShowStick(CogEvent e)
    {
        var el = (ElementType)e.Element;
        var at = new Vector3(e.X, e.Y, e.Z);
        BoltTrail.SparkBurst(at, el, 12, SpellConfig.StuckSizeMin.Value);
        BurstFx.Play(at, SpellConfig.StuckSizeMin.Value * 0.7f, false, ElementColorsGame.For(el), sparks: true);
        SpellSound.Stick(at);
        Cogs.Get(e.Enemy)?.Visual.Hit();
    }

    private static void ShowPop(CogEvent e)
    {
        var el = (ElementType)e.Element;
        var at = new Vector3(e.X, e.Y, e.Z);
        var cog = Cogs.Take(e.Enemy);
        cog?.Visual.Pop();
        bool streaks = BoltTrail.SparkBurst(at + Vector3.up * 0.4f, el, 14, e.Radius);
        BurstFx.Play(at, 1f, (e.Flags & 1) != 0, ElementColorsGame.For(el), sparks: !streaks);
        SpellSound.Pop(at);
        if ((e.Flags & 2) != 0 && SpellConfig.PopShake.Value && WoundSystem.PopShakes.TryShake(Time.unscaledTime))
        {
            try
            {
                var cs = Singleton<CameraShaker>.Instance;
                if (cs != null) cs.StartScreenShake(0.15f, 25f, 0.12f, at);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("bt-popshake", $"Borrowed Time: screen shake unavailable ({ex.Message}).");
            }
        }
    }

    private static void ShowFlight(CogEvent e)
    {
        var target = EnemyTransform(e.Enemy);
        if (target != null) WoundUpgrades.ExtraCogs.FlyVisualTo(new Vector3(e.X, e.Y, e.Z), target);
    }

    /// <summary>Late in the frame (client): the cogs spin, grow and follow their enemies (else the host's last position).</summary>
    public static void LateTick(float now)
    {
        if (!IsClient || Cogs.Count == 0) return;
        float dt = Time.deltaTime;
        foreach (var e in Cogs.All)
        {
            var t = EnemyTransform(e.Enemy);
            var at = t != null ? t.position + new Vector3(e.OffX, e.OffY, e.OffZ) : new Vector3(e.X, e.Y, e.Z);
            e.Visual.Update(e.Fill, now, dt, at);
        }
    }

    private static Transform? EnemyTransform(ulong id)
    {
        if (_enemyFrame != Time.frameCount)
        {
            _enemyFrame = Time.frameCount;
            EnemyById.Clear();
            var all = Enemy.AllEnemies;
            if (all != null)
                foreach (var en in all)
                    if (en != null)
                        EnemyById[en.NetworkObjectId] = en.transform;
        }

        return EnemyById.TryGetValue(id, out var t) && t != null ? t : null;
    }

    // ------------------------------------------------------------------ wire

    private static void Send(CustomMessagingManager cmm, string name, ulong to, byte[] data)
    {
        FastBufferWriter writer = default;
        bool created = false;
        try
        {
            writer = new FastBufferWriter(data.Length + 4, Allocator.Temp, -1);
            created = true;
            writer.WriteByteSafe((byte)(data.Length & 0xFF));
            writer.WriteByteSafe((byte)((data.Length >> 8) & 0xFF));
            writer.WriteByteSafe((byte)((data.Length >> 16) & 0xFF));
            writer.WriteBytesSafe((Il2CppStructArray<byte>)data, data.Length, 0);
            cmm.SendNamedMessage(name, to, writer, NetworkDelivery.ReliableFragmentedSequenced);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-cogsync-send", ex, Time.unscaledTime, 30f);
        }
        finally
        {
            if (created) writer.Dispose();
        }
    }

    private static byte[] Read(FastBufferReader reader)
    {
        reader.ReadByteSafe(out byte a);
        reader.ReadByteSafe(out byte b);
        reader.ReadByteSafe(out byte c);
        int n = a | (b << 8) | (c << 16);
        if (n <= 0 || n > 1 << 20) return Array.Empty<byte>();
        var buffer = new Il2CppStructArray<byte>(n);
        reader.ReadBytesSafe(ref buffer, n, 0);
        var data = new byte[n];
        for (int i = 0; i < n; i++) data[i] = buffer[i];
        return data;
    }
}
