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
/// that client the cog events and the cogs' state. Players without the mod are never sent anything; without it on the
/// host a client's hello goes unanswered and nothing changes.
/// <para>
/// 0.9.31 (Stefan's co-op on an Epic relay: lag, cogs late and on the wrong enemy, Dark ticks unseen): plants, pops and
/// flights go reliable the frame they happen, and a Stick plants the client's cog at once; each recorded tick and small
/// hit goes as a Tick event (pulse, fill, the tick's sparks), unreliable; the full state goes only when it changed (at
/// most 5 a second), a keep-alive every 1.5 s, and nothing without cogs (<see cref="CogSnapshotGate"/>, Net.CogSyncMode;
/// Legacy = the old 10-a-second reliable snapshot). Clients map a cog to the LIVE enemy with that NetworkObject id
/// (<see cref="NetIdIndex{T}"/>): pooled enemies that are inactive or despawned keep their old id and no longer win, and a
/// cog whose enemy is gone here is dropped. Also carries the friendly-fire ally cogs' messages (<see cref="AllyWounds"/>).
/// </para>
/// </summary>
internal static class CogSync
{
    private const string HelloName = "SpellBrigadeHourglassMage.CogHello";
    private const string StateName = "SpellBrigadeHourglassMage.CogState";
    private const string AllyHitName = "SpellBrigadeHourglassMage.AllyHit";
    private const string AllyStrikeName = "SpellBrigadeHourglassMage.AllyStrike";

    /// <summary>Above this a state message goes reliable (fragmented) even in Delta mode: unreliable ones must fit a packet.</summary>
    private const int UnreliableMax = 1100;

    private const float CheckEvery = 0.1f;
    private const float GoneAfter = 0.75f;

    private static IntPtr _registeredPtr = IntPtr.Zero;
    private static bool _helloSent;
    private static readonly HashSet<ulong> ModClients = new();
    private static readonly List<CogEvent> Pending = new();
    private static readonly List<CogEvent> PendingTicks = new();
    private static readonly List<CogEvent> State = new();
    private static readonly CogSnapshotGate Gate = new();
    private static float _nextCheck, _nextTicks;

    /// <summary>Delta: the ticks (visual only) go out at most this often, batched.</summary>
    private const float TicksEvery = 0.1f;
    private static int _loggedSends, _loggedReceives;

    // what went out, for the log (bytes a second to all clients)
    private static long _bytes, _messages;
    private static float _bytesSince = -1f;

    // client side
    private static readonly CogRegistry<StuckCog> Cogs = new() { PopGuard = 1f };
    private static readonly NetIdIndex<NetworkBehaviour> ById = new();
    private static readonly Dictionary<ulong, float> MissingSince = new();
    private static readonly Dictionary<ulong, float> Shown = new();
    private static int _indexFrame = -1;

    /// <summary>True on a client that receives the host's cogs (the host runs no wounds there).</summary>
    public static bool IsClient { get; private set; }

    /// <summary>0.9.31: the id both games know a networked thing by: its NetworkObject's id.</summary>
    public static ulong NetId(NetworkBehaviour b)
    {
        var no = b.NetworkObject;
        return no != null ? no.NetworkObjectId : b.NetworkObjectId;
    }

    private static CogSyncMode Mode => SpellConfig.CogSyncModeSetting?.Value ?? CogSyncMode.Delta;

    // ------------------------------------------------------------------ host: what WoundSystem reports

    public static void HostStick(Enemy? enemy, ElementType element, Vector3 at)
    {
        if (enemy == null) return;
        HostStickAt(NetId(enemy), element, at);
    }

    /// <summary>A cog stuck in the thing with network id <paramref name="id"/> (an enemy, or 0.9.31 a teammate).</summary>
    public static void HostStickAt(ulong id, ElementType element, Vector3 at)
    {
        if (ModClients.Count == 0) return;
        Pending.Add(new CogEvent { Kind = CogEventKind.Stick, Enemy = id, Element = (ushort)(int)element, X = at.x, Y = at.y, Z = at.z });
        Gate.Announce(id, 0);
    }

    public static void HostPop(Enemy? enemy, ElementType element, Vector3 at, float radius, bool paid, bool shake) =>
        HostPopAt(enemy != null ? NetId(enemy) : ulong.MaxValue, element, at, radius, paid, shake);

    public static void HostPopAt(ulong id, ElementType element, Vector3 at, float radius, bool paid, bool shake)
    {
        if (ModClients.Count == 0) return;
        Pending.Add(new CogEvent
        {
            Kind = CogEventKind.Pop, Enemy = id, Element = (ushort)(int)element,
            Flags = (byte)((paid ? 1 : 0) | (shake ? 2 : 0)), Radius = radius, X = at.x, Y = at.y, Z = at.z,
        });
    }

    /// <summary>A show-only flight: <paramref name="kind"/> 0 Chain, 1 Overkill, 2 +1 cog.</summary>
    public static void HostFlight(Vector3 from, HealthContainer? target, byte kind)
    {
        if (target == null || ModClients.Count == 0) return;
        var e = WoundSystem.EnemyOf(target);
        if (e == null) return;
        Pending.Add(new CogEvent { Kind = CogEventKind.Flight, Enemy = NetId(e), Flags = kind, X = from.x, Y = from.y, Z = from.z });
    }

    /// <summary>0.9.31: a cog recorded a tick (or, <paramref name="dot"/>, dealt its small hit): the clients pulse it and set its fill.</summary>
    public static void HostTick(Enemy? enemy, ElementType element, float fill, bool dot)
    {
        if (enemy == null) return;
        HostTickAt(NetId(enemy), element, fill, dot);
    }

    public static void HostTickAt(ulong id, ElementType element, float fill, bool dot)
    {
        if (ModClients.Count == 0) return;
        Gate.Announce(id, CogEvent.FillByte(fill));
        // one per cog per frame is enough (the last fill wins; a small hit outranks a tick)
        for (int i = 0; i < PendingTicks.Count; i++)
            if (PendingTicks[i].Kind == CogEventKind.Tick && PendingTicks[i].Enemy == id)
            {
                var t = PendingTicks[i];
                t.Fill = CogEvent.FillByte(fill);
                t.Flags |= (byte)(dot ? 1 : 0);
                PendingTicks[i] = t;
                return;
            }

        PendingTicks.Add(new CogEvent { Kind = CogEventKind.Tick, Enemy = id, Element = (ushort)(int)element, Fill = CogEvent.FillByte(fill), Flags = (byte)(dot ? 1 : 0) });
    }

    /// <summary>True on the host while a client with the mod listens.</summary>
    public static bool HasClients => ModClients.Count > 0;

    /// <summary>0.9.31: a damage number the host showed for a hit the clients can't see (<see cref="DamagePopupSync"/>).</summary>
    /// <param name="hostOnly">0.9.32: a hit only the host simulates (Flags bit 1): the client plays its crit sound.</param>
    public static void HostDamage(ulong id, ulong owner, float display, float effective, ElementType element, bool crit, byte popupType, bool hostOnly)
    {
        if (ModClients.Count == 0 || PendingTicks.Count > 512) return;
        PendingTicks.Add(new CogEvent
        {
            Kind = CogEventKind.Damage, Enemy = id, Owner = owner, Radius = display, X = effective, Element = (ushort)(int)element,
            Flags = (byte)((crit ? 1 : 0) | (hostOnly ? 2 : 0)), Fill = popupType,
        });
    }

    /// <summary>0.9.32: an element effect of the cogs' own hits (<see cref="ProcSync"/>), for the clients' copies.</summary>
    public static void HostProc(ulong id, byte kind, ushort element, float x, float amount)
    {
        if (ModClients.Count == 0 || PendingTicks.Count > 512) return;
        PendingTicks.Add(new CogEvent { Kind = CogEventKind.Proc, Enemy = id, Element = element, Flags = kind, X = x, Radius = amount });
    }

    // ------------------------------------------------------------------ ally cogs (0.9.31): owner <-> host

    /// <summary>
    /// This game's own player lost health to a teammate's spell (<see cref="AllyHitHook"/>): the host runs the ally cogs,
    /// so tell it (or, on the host, hand it over directly).
    /// </summary>
    public static void SendAllyHit(ulong target, ulong source, float lost, ElementType element, bool bolt)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening) return;
        if (nm.IsServer)
        {
            AllyWounds.OnHit(target, source, lost, element, bolt, Time.time);
            return;
        }

        var cmm = nm.CustomMessagingManager;
        if (cmm == null || !nm.IsConnectedClient) return;
        Send(cmm, AllyHitName, NetworkManager.ServerClientId, AllyCodec.EncodeHit(target, source, lost, (ushort)(int)element, bolt), NetworkDelivery.Reliable);
    }

    /// <summary>The host: an ally cog's small hit or pop on <paramref name="target"/>, dealt by that player's own game.</summary>
    public static void SendAllyStrike(ulong target, ulong owner, float damage, ElementType element, bool pop, float critBonus)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening) return;
        if (target == nm.LocalClientId)
        {
            AllyWounds.ApplyStrike(target, owner, damage, element, pop, critBonus);
            return;
        }

        var cmm = nm.CustomMessagingManager;
        if (cmm == null || !ModClients.Contains(target))
        {
            ModLog.WarnOnce("bt-ally-nomod", $"Borrowed Time: an ally cog on player {target} can't hit: their game hasn't said it has the mod.");
            return;
        }

        Send(cmm, AllyStrikeName, target, AllyCodec.EncodeStrike(target, owner, damage, (ushort)(int)element, pop, critBonus), NetworkDelivery.Reliable);
    }

    private static void OnAllyHit(ulong sender, FastBufferReader reader)
    {
        try
        {
            var msg = AllyCodec.DecodeHit(Read(reader));
            if (msg == null) return;
            var (target, source, lost, element, bolt) = msg.Value;
            if (target != sender) return; // a game only reports hits on its own player
            AllyWounds.OnHit(target, source, lost, (ElementType)element, bolt, Time.time);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-ally-hit", ex, Time.unscaledTime, 30f);
        }
    }

    private static void OnAllyStrike(ulong sender, FastBufferReader reader)
    {
        try
        {
            if (sender != NetworkManager.ServerClientId) return;
            var msg = AllyCodec.DecodeStrike(Read(reader));
            if (msg == null) return;
            var (target, owner, damage, element, pop, crit) = msg.Value;
            AllyWounds.ApplyStrike(target, owner, damage, (ElementType)element, pop, crit);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-ally-strike", ex, Time.unscaledTime, 30f);
        }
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
                if (nm.IsServer)
                {
                    cmm.RegisterNamedMessageHandler(HelloName, new Action<ulong, FastBufferReader>(OnHello));
                    cmm.RegisterNamedMessageHandler(AllyHitName, new Action<ulong, FastBufferReader>(OnAllyHit));
                }
                else
                {
                    cmm.RegisterNamedMessageHandler(StateName, new Action<ulong, FastBufferReader>(OnState));
                    cmm.RegisterNamedMessageHandler(AllyStrikeName, new Action<ulong, FastBufferReader>(OnAllyStrike));
                }

                ModLog.Info($"Borrowed Time: cog sync listening as {(nm.IsServer ? "host" : "client")} ({Mode}).");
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
            Send(cmm, HelloName, NetworkManager.ServerClientId, CogSyncCodec.Hello(), NetworkDelivery.ReliableFragmentedSequenced);
        }
    }

    private static void Reset()
    {
        _registeredPtr = IntPtr.Zero;
        _helloSent = false;
        ModClients.Clear();
        Pending.Clear();
        PendingTicks.Clear();
        Gate.Reset();
        IsClient = false;
        foreach (var c in Cogs.Clear()) c.Vanish();
        MissingSince.Clear();
        Shown.Clear();
    }

    private static void HostSend(NetworkManager nm, CustomMessagingManager cmm, float now)
    {
        if (ModClients.Count == 0)
        {
            Pending.Clear();
            PendingTicks.Clear();
            return;
        }

        if (nm.ConnectedClients != null)
            ModClients.RemoveWhere(id => !nm.ConnectedClients.ContainsKey(id));
        var mode = Mode;
        Gate.Mode = mode;

        // the state: looked at every 0.1 s at most; the gate decides whether it goes
        bool snapshot = false;
        if (mode == CogSyncMode.Legacy || now >= _nextCheck || now < _nextCheck - 1f)
        {
            _nextCheck = now + CheckEvery;
            State.Clear();
            WoundSystem.Snapshot(State);
            AllyWounds.Snapshot(State);
            snapshot = Gate.ShouldSend(now, State);
        }

        if (mode == CogSyncMode.Legacy)
        {
            // as before 0.9.31: everything in one reliable message (the ticks too)
            if (Pending.Count == 0 && PendingTicks.Count == 0 && !snapshot) return;
            var all = new List<CogEvent>(Pending);
            all.AddRange(PendingTicks);
            if (snapshot) all.AddRange(State);
            Pending.Clear();
            PendingTicks.Clear();
            SendAll(cmm, CogSyncCodec.Encode(all, snapshot), NetworkDelivery.ReliableFragmentedSequenced, all.Count);
            return;
        }

        // Delta: plants / pops / flights reliable, now; ticks and the state unreliable (reliable when too big)
        if (Pending.Count > 0)
        {
            var events = new List<CogEvent>(Pending);
            Pending.Clear();
            SendAll(cmm, CogSyncCodec.Encode(events, false), NetworkDelivery.ReliableSequenced, events.Count);
        }

        if (snapshot || PendingTicks.Count > 0 && (now >= _nextTicks || now < _nextTicks - 1f))
        {
            _nextTicks = now + TicksEvery;
            var light = new List<CogEvent>(PendingTicks);
            PendingTicks.Clear();
            if (snapshot) light.AddRange(State);
            var data = CogSyncCodec.Encode(light, snapshot);
            // the empty snapshot (the last cog went without a pop here) must arrive: reliable
            bool reliable = data.Length > UnreliableMax || snapshot && State.Count == 0;
            SendAll(cmm, data, reliable ? NetworkDelivery.ReliableFragmentedSequenced : NetworkDelivery.UnreliableSequenced, light.Count);
        }

        if (_bytesSince < 0f) _bytesSince = now;
        else if (now - _bytesSince >= 30f)
        {
            ModLog.Info(FormattableString.Invariant(
                $"Borrowed Time: cog sync ({mode}) sent {_bytes / (now - _bytesSince):0} bytes/s in {_messages / (now - _bytesSince):0.#} messages/s to {ModClients.Count} client(s)."));
            _bytes = 0;
            _messages = 0;
            _bytesSince = now;
        }
    }

    private static void SendAll(CustomMessagingManager cmm, byte[] data, NetworkDelivery delivery, int events)
    {
        foreach (var id in ModClients)
        {
            Send(cmm, StateName, id, data, delivery);
            _bytes += data.Length + 3;
            _messages++;
        }

        if (_loggedSends++ < 3) ModLog.Info($"Borrowed Time: cog sync sent {events} event(s) to {ModClients.Count} client(s) ({data.Length} bytes, {delivery}).");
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
            _nextCheck = 0f;
            Gate.Force(); // the state right away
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
            Cogs.Now = Time.time;
            if (_loggedReceives++ < 3) ModLog.Info($"Borrowed Time: cog sync received {events.Count} event(s){(full ? " (snapshot)" : "")}.");
            foreach (var e in events)
                switch (e.Kind)
                {
                    case CogEventKind.Stick: ShowStick(e); break;
                    case CogEventKind.Pop: ShowPop(e); break;
                    case CogEventKind.Flight: ShowFlight(e); break;
                    case CogEventKind.Tick: ShowTick(e); break;
                    case CogEventKind.Damage: DamagePopupSync.Show(e, EnemyTransform(e.Enemy)); break;
                    case CogEventKind.Proc: ProcSync.Show(e, EnemyTransform(e.Enemy)); break;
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
        // 0.9.31: the cog appears now, not at the next state message
        var t = EnemyTransform(e.Enemy);
        var off = t != null ? at - t.position : Vector3.zero;
        var entry = Cogs.Plant(e, (off.x, off.y, off.z), Create);
        if (entry != null)
        {
            Shown[e.Enemy] = 0f;
            entry.Visual.Hit();
        }
    }

    private static void ShowTick(CogEvent e)
    {
        var entry = Cogs.Tick(e);
        if (entry == null) return;
        entry.Visual.Hit();
        if ((e.Flags & 1) != 0)
        {
            // the small hit (Dark's corruption ticks among them): a few sparks in the element's colour off the cog
            var el = (ElementType)e.Element;
            BoltTrail.SparkBurst(entry.Visual.Centre, el, 6, entry.Visual.Radius);
            SpellSound.Hit(entry.Visual.Centre); // 0.9.32: the small hit's sound, as on the host
        }
    }

    private static void ShowPop(CogEvent e)
    {
        var el = (ElementType)e.Element;
        var at = new Vector3(e.X, e.Y, e.Z);
        var cog = Cogs.Take(e.Enemy);
        Shown.Remove(e.Enemy);
        MissingSince.Remove(e.Enemy);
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

    /// <summary>
    /// Late in the frame (client): the cogs spin, grow (smoothly towards the host's fill) and follow their enemies; one
    /// whose enemy is gone here for <see cref="GoneAfter"/> s is dropped.
    /// </summary>
    public static void LateTick(float now)
    {
        if (!IsClient || Cogs.Count == 0) return;
        float dt = Time.deltaTime;
        List<ulong>? gone = null;
        foreach (var e in Cogs.All)
        {
            var t = EnemyTransform(e.Enemy);
            if (t == null)
            {
                if (!MissingSince.TryGetValue(e.Enemy, out var since)) MissingSince[e.Enemy] = now;
                else if (now - since > GoneAfter) (gone ??= new List<ulong>()).Add(e.Enemy);
            }
            else MissingSince.Remove(e.Enemy);

            float shown = Shown.TryGetValue(e.Enemy, out var s) ? s : e.Fill;
            shown = Mathf.MoveTowards(shown, e.Fill, dt * 2.5f);
            Shown[e.Enemy] = shown;
            var at = t != null ? t.position + new Vector3(e.OffX, e.OffY, e.OffZ) : new Vector3(e.X, e.Y, e.Z);
            e.Visual.Update(shown, now, dt, at);
        }

        if (gone != null)
            foreach (var id in gone)
            {
                Cogs.Drop(id)?.Visual.Vanish();
                MissingSince.Remove(id);
                Shown.Remove(id);
            }
    }

    /// <summary>
    /// 0.9.32 (perf): the enemies and players by network id, rebuilt at most every <see cref="IndexEvery"/> s, or at
    /// once (once a frame) when an id isn't found. Each hit is checked live (still spawned, still that id, active), so a
    /// pooled enemy that came back under a new id is never followed by an old cog. Was: every enemy walked every frame.
    /// </summary>
    private static Transform? EnemyTransform(ulong id)
    {
        float real = Time.realtimeSinceStartup;
        if (real - _indexAt > IndexEvery) Reindex(real);
        var b = Live(ById.Get(id), id);
        if (b == null && _indexFrame != Time.frameCount)
        {
            Reindex(real);
            b = Live(ById.Get(id), id);
        }

        return b != null ? b.transform : null;
    }

    private const float IndexEvery = 0.25f;
    private static float _indexAt = -10f;

    private static NetworkBehaviour? Live(NetworkBehaviour? b, ulong id)
    {
        if (b == null || b.WasCollected || !b.IsSpawned || NetId(b) != id) return null;
        return b.gameObject.activeInHierarchy ? b : null;
    }

    private static void Reindex(float real)
    {
        _indexFrame = Time.frameCount;
        _indexAt = real;
        ById.Clear();
        var all = Enemy.AllEnemies;
        if (all != null)
            for (int i = 0, n = all.Count; i < n; i++)
            {
                var en = all[i];
                if (en != null && !en.WasCollected)
                    ById.Add(NetId(en), en, en.IsSpawned, en.isActiveAndEnabled && en.gameObject.activeInHierarchy);
            }

        // 0.9.31: ally cogs float above teammates (their player's id in the event)
        var mgr = GameplayPlayerManager.Instance;
        var alive = mgr != null ? mgr.AlivePlayers : null;
        if (alive != null)
            for (int i = 0, n = alive.Count; i < n; i++)
            {
                var p = alive[i];
                if (p != null && !p.WasCollected)
                    ById.Add(NetId(p), p, p.IsSpawned, p.gameObject.activeInHierarchy);
            }
    }

    // ------------------------------------------------------------------ wire

    private static void Send(CustomMessagingManager cmm, string name, ulong to, byte[] data, NetworkDelivery delivery)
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
            cmm.SendNamedMessage(name, to, writer, delivery);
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
