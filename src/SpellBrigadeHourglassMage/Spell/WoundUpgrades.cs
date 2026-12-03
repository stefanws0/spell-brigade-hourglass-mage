namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Game;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UObject = UnityEngine.Object;

/// <summary>
/// Temporal Wound's red upgrades in the game: who has which (<see cref="Has"/>), the test hotkeys, the offers, and
/// Haste and the +1 cog. Overkill and Chain themselves live in <see cref="WoundSystem"/>. (Burst is just the host
/// spell's own vanilla variant: nothing of ours.)
///
/// Offers (as 0.7.21 did for the old set): runtime <c>SpellVariantData</c> (204 Overkill, 205 Chain, 206 Haste, 207 +1 cog:
/// ids the game doesn't use) for the host spell's configuration, registered in <c>ImprovementsManager.spellVariants</c>
/// on every peer, and their cards put in this client's variant shop only while the local player is a Horatio. A pick
/// goes through the game (AddSpellVariant, its RPC, PlayerStats), which counts and syncs the stacks.
/// </summary>
internal static class WoundUpgrades
{
    private static readonly Dictionary<(ulong, int), bool> Grants = new();
    private static readonly Dictionary<(ulong, int), int> Baseline = new();
    private static readonly Dictionary<(ulong, int), (bool Has, float At)> Cache = new();
    private static readonly Dictionary<int, SpellVariantData> Data = new();
    private static readonly Dictionary<int, SpellVariantItem> Items = new();
    private static StoreItemDatabase? _db;
    private static IntPtr _imList, _dbList;
    private static float _nextSync;
    private static string _banner = "";
    private static float _bannerUntil;

    /// <summary>0.9.33: when the last hotkey message was set (unscaled time; the self-test's banner check).</summary>
    public static float LastSayAt { get; private set; } = -100f;

    public static string TitleKey(int v) => $"HourglassMage_BT_Variant{v}";

    public static string DescKey(int v) => $"HourglassMage_BT_Variant{v}_Description";

    /// <summary>Does <paramref name="owner"/> have <paramref name="variant"/> (picked in the game, or a test grant)?</summary>
    public static bool Has(ulong owner, int variant)
    {
        float t = Time.unscaledTime;
        if (Cache.TryGetValue((owner, variant), out var hit) && t - hit.At < 0.5f) return hit.Has;
        bool has = Grants.TryGetValue((owner, variant), out var g) && g || GameStacks(owner, variant) > Base(owner, variant);
        Cache[(owner, variant)] = (has, t);
        return has;
    }

    private static int Base(ulong owner, int v) => Baseline.TryGetValue((owner, v), out var b) ? b : 0;

    /// <summary>0.9.23: how often <paramref name="owner"/> picked <paramref name="variant"/> this run (a test grant counts once).</summary>
    public static int Stacks(ulong owner, int variant)
    {
        float t = Time.unscaledTime;
        if (StackCache.TryGetValue((owner, variant), out var hit) && t - hit.At < 0.5f) return hit.N;
        int n = Math.Max(0, GameStacks(owner, variant) - Base(owner, variant));
        if (GrantCount.TryGetValue((owner, variant), out var g)) n += g;
        StackCache[(owner, variant)] = (n, t);
        return n;
    }

    private static readonly Dictionary<(ulong, int), (int N, float At)> StackCache = new();
    private static readonly Dictionary<(ulong, int), int> GrantCount = new();

    /// <summary>The game's count of a variant on the host spell for <paramref name="owner"/> (allocates: callers cache).</summary>
    public static int GameStacks(ulong owner, int variant)
    {
        try
        {
            var id = Horatios.Get(owner);
            var list = id != null && id.stats != null ? id.stats.GetSpellVariants(Horatios.Host) : null;
            int n = 0;
            if (list != null)
                foreach (var v in list)
                    if ((int)v == variant)
                        n++;
            return n;
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("bt-variants", $"Borrowed Time: couldn't read spell variants ({ex.Message}).");
            return 0;
        }
    }

    public static void Tick(float now)
    {
        Hotkeys();
        if (Time.unscaledTime >= _nextSync)
        {
            _nextSync = Time.unscaledTime + 2f;
            try
            {
                SyncStore();
            }
            catch (Exception ex)
            {
                ModLog.ErrorThrottled("bt-wound-store", ex, Time.unscaledTime, 60f);
            }
        }

        Hasted.Tick(now);
        ExtraCogs.Tick(now);
    }

    /// <summary>A cast of ours (the bolt just left): a new visited set; the +1 cog; Haste's cog at a teammate.</summary>
    public static void OnCast(ulong owner, Vector3 from, ElementType element, ElementColors look)
    {
        if (!WoundSystem.IsHost) return;
        long cast = WoundSystem.NewCast(owner);
        // 0.9.23: +1 Split (was +1 cog) adds a split generation (WoundSystem.SplitFrom), no extra thrown cog
        if (!Has(owner, WoundVariants.Haste)) return;
        var mgr = GameplayPlayerManager.Instance;
        if (mgr == null || mgr.AlivePlayers == null) return;
        GameplayPlayer? best = null;
        float bestD = WoundVariants.HasteReach * WoundVariants.HasteReach;
        // 0.9.22 stopgap: only a player on this machine gets the cast speed (no network message yet), so only they're picked
        var nm = NetworkManager.Singleton;
        ulong local = nm != null ? nm.LocalClientId : 0UL;
        foreach (var p in mgr.AlivePlayers)
        {
            if (p == null || !CoopRules.HasteTarget(p.OwnerClientId, owner, local, Hasted.IsHasted(p.OwnerClientId), GameBuff.Available())) continue;
            float d = (p.transform.position - from).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = p;
            }
        }

        if (best != null) Hasted.Start(best, SpellConfig.HasteSeconds.Value, look);
    }

    /// <summary>A wound of <paramref name="owner"/> popped: solo Haste hastes Horatio himself for 1.5 s.</summary>
    public static void OnPop(ulong owner)
    {
        if (!Has(owner, WoundVariants.Haste)) return;
        var mgr = GameplayPlayerManager.Instance;
        if (mgr == null || mgr.AlivePlayers == null || mgr.AlivePlayers.Count > 1) return; // solo only
        foreach (var p in mgr.AlivePlayers)
            if (p != null && p.OwnerClientId == owner)
                Hasted.Start(p, CoopRules.HasteSoloSeconds(SpellConfig.HasteSoloSeconds.Value, SpellConfig.Cooldown.Value), ElementLook.Gold);
    }

    // ------------------------------------------------------------------ test hotkeys (Debug.Hotkey)

    private static void Hotkeys()
    {
        if (!ModConfig.DebugHotkey.Value) return;
        var k = Keyboard.current;
        if (k == null || !(k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed)) return;
        int v = k.digit1Key.wasPressedThisFrame ? WoundVariants.Overkill
            : k.digit2Key.wasPressedThisFrame ? WoundVariants.Chain
            : k.digit3Key.wasPressedThisFrame ? WoundVariants.Haste
            : k.digit4Key.wasPressedThisFrame ? WoundVariants.ExtraCog
            : k.digit0Key.wasPressedThisFrame ? -1 : -2;
        if (v != -2) Grant(v);
    }

    /// <summary>The hotkeys' work (also the self-test's): 204-207 on, -1 = all off.</summary>
    public static void Grant(int v)
    {
        var nm = NetworkManager.Singleton;
        ulong me = nm != null ? nm.LocalClientId : 0UL;
        Cache.Clear();
        if (v == -1)
        {
            foreach (var o in WoundVariants.Ours)
            {
                Grants.Remove((me, o));
                GrantCount.Remove((me, o));
                Baseline[(me, o)] = GameStacks(me, o); // what the game has now no longer counts
            }

            Say("Borrowed Time test: Overkill, Chain, Haste and +1 cog off.");
            return;
        }

        Grants[(me, v)] = true;
        GrantCount[(me, v)] = (GrantCount.TryGetValue((me, v), out var c) ? c : 0) + 1; // 0.9.23: a test grant per pick (+1 Split stacks)
        StackCache.Clear();
        Say($"Borrowed Time test: {WoundVariants.Name(v)} on.");
    }

    private static void Say(string msg)
    {
        ModLog.Info(msg);
        _banner = msg;
        LastSayAt = Time.unscaledTime;
        _bannerUntil = LastSayAt + 3f;
    }

    /// <summary>The last hotkey message, for 3 s (BorrowedTimeRunner.OnGUI draws it).</summary>
    public static string Banner => Time.unscaledTime < _bannerUntil ? _banner : "";

    // ------------------------------------------------------------------ offers

    private static void SyncStore()
    {
        var im = NetworkSingleton<ImprovementsManager>.Instance;
        if (im == null || im.spellVariants == null) return; // not in a run
        var hostCfg = CharacterInfoDisplay.GetSpellData(Horatios.Host)?.Configuration;
        if (hostCfg == null) return;
        foreach (var v in WoundVariants.Ours)
        {
            if (Data.TryGetValue(v, out var d) && d != null && !d.WasCollected) continue;
            d = ScriptableObject.CreateInstance(Il2CppInterop.Runtime.Il2CppType.Of<SpellVariantData>()).Cast<SpellVariantData>();
            d.name = "HourglassMage_BT_" + WoundVariants.Name(v);
            d.hideFlags = HideFlags.DontUnloadUnusedAsset;
            d.Configuration = hostCfg;
            d.SpellVariant = (SpellVariant)v;
            d.RepeatAmount = WoundVariants.MaxStacks(v, SpellConfig.SplitGenerationsMax.Value); // +2 Max Size: 3 picks
            d.UsesDynamicRepeatLogic = false;
            d.HideForSinglePlayer = false;
            d.StatModifiers = new Il2CppSystem.Collections.Generic.List<StaticStatModifier>();
            d.Parameters = new Il2CppSystem.Collections.Generic.List<Parameter>();
            d.TitleEntry = TitleKey(v);
            d.DescriptionEntry = DescKey(v);
            d.IsIncludedInDemo = true;
            d.Disabled = false;
            Data[v] = d;
            Items.Remove(v);
        }

        if (im.spellVariants.Pointer != _imList)
        {
            _imList = im.spellVariants.Pointer;
            foreach (var v in WoundVariants.Ours)
                if (!im.spellVariants.Contains(Data[v]))
                    im.spellVariants.Add(Data[v]);
            ModLog.Info("Borrowed Time: red upgrades registered with the game's spell variants (Overkill 204, Chain 205, Haste 206, +1 cog 207).");
        }

        RegisterInRepository();

        var db = Database();
        if (db == null || db.spellVariantItems == null) return;
        var list = db.spellVariantItems;
        var local = Horatios.LocalHoratio;
        foreach (var v in WoundVariants.Ours)
        {
            if (!Items.TryGetValue(v, out var it) || it == null)
                Items[v] = it = new SpellVariantItem(TitleKey(v), DescKey(v), Data[v]);
            // 0.9.29: the game doesn't hold our cards to RepeatAmount, so a red leaves the shop once picked to its max
            bool want = local != null && WoundVariants.Offerable(Stacks(local.OwnerClientId, v), WoundVariants.MaxStacks(v, SpellConfig.SplitGenerationsMax.Value));
            bool has = list.Contains(it);
            if (!want && has && local != null) ModLog.Info($"Borrowed Time: {WoundVariants.Name(v)} picked to its max; no longer offered.");
            if (want && !has) list.Add(it);
            else if (!want && has) list.Remove(it);
        }

        if (list.Pointer != _dbList)
        {
            _dbList = list.Pointer;
            ModLog.Info($"Borrowed Time: red upgrades {(local != null ? "offered in" : "kept out of")} this client's variant shop ({list.Count} variant cards).");
        }
    }

    private static IntPtr _repoList;

    /// <summary>
    /// 0.9.12: the escape menu's spell details (SpellStatDetailsPanel.SetVariants -> SpellVariantEntry.Show) look each
    /// variant up in StoreItemDataRepository (Get(spell, variant)); ours weren't there, so Show threw a
    /// NullReferenceException as soon as one was picked. Our runtime SpellVariantData go into the repository's list.
    /// </summary>
    private static void RegisterInRepository()
    {
        try
        {
            var list = StoreItemDataRepository.Get();
            if (list == null || list.Pointer == _repoList && AllFound()) return;
            int added = 0;
            foreach (var v in WoundVariants.Ours)
                if (Data.TryGetValue(v, out var d) && d != null && !list.Contains(d))
                {
                    list.Add(d);
                    added++;
                }

            _repoList = list.Pointer;
            ModLog.Info($"Borrowed Time: red upgrades {(added > 0 ? "added to" : "already in")} the game's item repository " +
                        $"(details panel lookups: {(AllFound() ? "all found" : "NOT found, the details guard covers them")}).");
        }
        catch (Exception ex)
        {
            ModLog.Info($"Borrowed Time: couldn't add the red upgrades to the item repository ({ex.Message}); the details guard covers them.");
        }
    }

    private static bool AllFound()
    {
        foreach (var v in WoundVariants.Ours)
            if (StoreItemDataRepository.Get(Horatios.Host, (SpellVariant)v) == null)
                return false;
        return true;
    }

    private static StoreItemDatabase? Database()
    {
        if (_db != null && !_db.WasCollected) return _db;
        var sm = NetworkSingleton<StoreManager>.Instance;
        var f = sm != null ? sm.storeInventoryGeneratorFactory?.TryCast<StoreInventoryGeneratorFactory>() : null;
        _db = f?.storeItemDatabase?.TryCast<StoreItemDatabase>();
        return _db;
    }

    // ------------------------------------------------------------------ +1 cog

    /// <summary>
    /// The +1 cog: one more cog per cast, thrown by the mod (the Orb has no vanilla Extra Projectile variant) at the
    /// next-nearest enemy no cog of this cast has been in, leaving 12° off the line to it; on arrival it sticks a wound
    /// (no hit of its own: the wound is the point).
    /// </summary>
    internal static class ExtraCogs
    {
        private sealed class Flight
        {
            public Transform T = null!;
            public HealthContainer Target = null!;
            public Vector3 From, Side;
            public float Start;
            public ulong Owner;
            public long Cast;
            public ElementType Element;

            // 0.9.22 cog sync: a client's show-only flight follows a transform (its enemy), not a health container
            public bool Follows;
            public int SplitGen = -1; // 0.9.23: a split cog of this generation (-1: not a split cog)
            public int BounceLeft; // 0.9.23: a bounce (bounces left including this one; 0: not a bounce)
            public Transform? Follow;
            public Vector3 LastTo;
        }

        private const float FlightTime = 0.3f;
        private static readonly List<Flight> Live = new();

        public static void Throw(ulong owner, Vector3 from, ElementType element, ElementColors look, long cast)
        {
            var target = WoundSystem.NearestFor(from, 14f, cast, skip: 1);
            if (target == null) return;
            var go = new GameObject("HourglassMage_ExtraCog");
            var cog = FrameMeshes.Get(FrameMeshes.CogName);
            if (cog != null)
            {
                var body = MeshBuild.Part(go.transform, "Cog", cog, FrameMeshes.Material(FrameMeshes.CogName), Vector3.zero);
                body.localRotation = Quaternion.Euler(90f, 0f, 0f);
                body.localScale = Vector3.one * (SpellConfig.BoltSize.Value / 2f);
            }

            var to = target.transform.position - from;
            to.y = 0f;
            var side = Quaternion.Euler(0f, WoundVariants.ExtraFan, 0f) * to - to; // the fan: an arc 12° off the line
            Live.Add(new Flight { T = go.transform, Target = target, From = from + Vector3.up * 0.8f, Side = side * 0.5f, Start = Time.time, Owner = owner, Cast = cast, Element = element });
            CogSync.HostFlight(from + Vector3.up * 0.8f, target, 2);
        }

        /// <summary>
        /// 0.9.23: a smaller cog springing out of the enemy hit (<paramref name="index"/> fans it left or right) to
        /// <paramref name="target"/>; on arrival it sticks a split wound there.
        /// </summary>
        public static void ThrowSplit(ulong owner, Vector3 from, HealthContainer target, ElementType element, long cast, int index, int gen)
        {
            var go = new GameObject("HourglassMage_SplitCog");
            var cog = FrameMeshes.Get(FrameMeshes.CogName);
            if (cog != null)
            {
                var body = MeshBuild.Part(go.transform, "Cog", cog, FrameMeshes.Material(FrameMeshes.CogName), Vector3.zero);
                body.localRotation = Quaternion.Euler(90f, 0f, 0f);
                body.localScale = Vector3.one * (SpellConfig.BoltSize.Value * (gen <= 1 ? 0.35f : 0.28f));
            }

            var to = target.transform.position - from;
            to.y = 0f;
            var side = Quaternion.Euler(0f, index % 2 == 0 ? 25f : -25f, 0f) * to - to; // springing out to either side
            Live.Add(new Flight { T = go.transform, Target = target, From = from, Side = side * 0.5f + Vector3.up * 0.6f, Start = Time.time, Owner = owner, Cast = cast, Element = element, SplitGen = gen });
        }

        /// <summary>0.9.23: the thrown cog bouncing on to <paramref name="target"/> (a short low arc; a hit on arrival).</summary>
        public static void ThrowBounce(ulong owner, Vector3 from, HealthContainer target, ElementType element, long cast, int left)
        {
            var go = new GameObject("HourglassMage_BounceHit");
            var cog = FrameMeshes.Get(FrameMeshes.CogName);
            if (cog != null)
            {
                var body = MeshBuild.Part(go.transform, "Cog", cog, FrameMeshes.Material(FrameMeshes.CogName), Vector3.zero);
                body.localRotation = Quaternion.Euler(90f, 0f, 0f);
                body.localScale = Vector3.one * (SpellConfig.BoltSize.Value / 2f);
            }

            Live.Add(new Flight { T = go.transform, Target = target, From = from, Side = Vector3.up * 0.5f, Start = Time.time, Owner = owner, Cast = cast, Element = element, BounceLeft = left });
        }

        /// <summary>A cog flying from <paramref name="from"/> to <paramref name="target"/> for show only (Chain bounces, Overkill jumps).</summary>
        public static void FlyVisual(Vector3 from, HealthContainer target)
        {
            var go = new GameObject("HourglassMage_BounceCog");
            var cog = FrameMeshes.Get(FrameMeshes.CogName);
            if (cog != null)
            {
                var body = MeshBuild.Part(go.transform, "Cog", cog, FrameMeshes.Material(FrameMeshes.CogName), Vector3.zero);
                body.localRotation = Quaternion.Euler(90f, 0f, 0f);
                body.localScale = Vector3.one * (SpellConfig.StuckSizeMin.Value / 2f);
            }

            Live.Add(new Flight { T = go.transform, Target = target, From = from, Side = Vector3.up * 0.8f, Start = Time.time, Cast = -1 });
        }

        /// <summary>0.9.22 cog sync (client): a show-only cog flying from <paramref name="from"/> to <paramref name="target"/>.</summary>
        public static void FlyVisualTo(Vector3 from, Transform target)
        {
            var go = new GameObject("HourglassMage_BounceCog");
            var cog = FrameMeshes.Get(FrameMeshes.CogName);
            if (cog != null)
            {
                var body = MeshBuild.Part(go.transform, "Cog", cog, FrameMeshes.Material(FrameMeshes.CogName), Vector3.zero);
                body.localRotation = Quaternion.Euler(90f, 0f, 0f);
                body.localScale = Vector3.one * (SpellConfig.StuckSizeMin.Value / 2f);
            }

            Live.Add(new Flight { T = go.transform, Follows = true, Follow = target, LastTo = target.position, From = from, Side = Vector3.up * 0.8f, Start = Time.time, Cast = -1 });
        }

        public static void Tick(float now)
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                var f = Live[i];
                float u = (now - f.Start) / FlightTime;
                if (f.Follows)
                {
                    if (f.Follow != null) f.LastTo = f.Follow.position;
                    if (u >= 1f)
                    {
                        if (f.T != null) UObject.Destroy(f.T.gameObject);
                        Live.RemoveAt(i);
                        continue;
                    }

                    var dest = f.LastTo + Vector3.up * 0.8f;
                    if (f.T != null)
                    {
                        f.T.position = Vector3.Lerp(f.From, dest, u) + f.Side * (4f * u * (1f - u));
                        f.T.rotation = Quaternion.Euler(0f, now * SpellConfig.BoltSpin.Value % 360f, 0f);
                    }

                    continue;
                }

                bool gone = f.Target == null || f.Target.WasCollected || f.Target.CurrentHealth <= 0f || f.Cast < 0 && u >= 1f;
                if (u >= 1f || gone)
                {
                    if (!gone && f.BounceLeft > 0) WoundSystem.OnBounceArrive(f.Target, f.Owner, f.Element, f.Cast, f.BounceLeft, now);
                    else if (!gone) WoundSystem.OnCogHit(f.Target, f.Owner, now, f.Element, f.Cast, splitGen: f.SplitGen);
                    if (f.T != null) UObject.Destroy(f.T.gameObject);
                    Live.RemoveAt(i);
                    continue;
                }

                var to = f.Target.transform.position + Vector3.up * 0.8f;
                var p = Vector3.Lerp(f.From, to, u) + f.Side * (4f * u * (1f - u));
                if (f.T != null)
                {
                    f.T.position = p;
                    f.T.rotation = Quaternion.Euler(0f, now * SpellConfig.BoltSpin.Value % 360f, 0f);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Haste

    /// <summary>
    /// Hasted players: a cog orbiting their feet (r 0.6 m, fast spin, the cast's field) for the duration, and +25 % cast
    /// speed: every spell's FireRate base value on THEIR stats x1.25, put back after. That only takes effect for a
    /// player whose own game runs here (the host's own Horatio, solo); a remote teammate's casts run on their machine,
    /// which this host can't reach without a network message of its own (not built). No move speed yet.
    /// </summary>
    internal static class Hasted
    {
        private sealed class Entry
        {
            public GameplayPlayer Player = null!;
            public float Until;
            public GameObject? Orbit;
            public Transform? Spin;
            public bool ViaGame;
            public readonly List<(Stat Stat, float Before)> Boosted = new();
        }

        private static readonly List<Entry> Live = new();

        public static int Count => Live.Count;

        public static bool IsHasted(ulong client)
        {
            foreach (var e in Live)
                if (e.Player != null && e.Player.OwnerClientId == client)
                    return true;
            return false;
        }

        public static void Start(GameplayPlayer p, float seconds, ElementColors look)
        {
            foreach (var e in Live)
                if (e.Player != null && e.Player.Pointer == p.Pointer)
                {
                    e.Until = Math.Max(e.Until, Time.time + seconds);
                    if (e.ViaGame) GameBuff.Apply(p.OwnerClientId, SpellConfig.HastePercent.Value, e.Until - Time.time); // refreshed
                    return;
                }

            var entry = new Entry { Player = p, Until = Time.time + seconds };
            try
            {
                entry.Orbit = new GameObject("HourglassMage_HasteCog");
                entry.Orbit.transform.SetParent(p.transform, false);
                entry.Spin = new GameObject("Spin").transform;
                entry.Spin.SetParent(entry.Orbit.transform, false);
                var cog = FrameMeshes.Get(FrameMeshes.CogName);
                if (cog != null)
                {
                    // about 0.3 m across, at hip height (0.8.1 review: the small cog at the feet was lost)
                    var body = MeshBuild.Part(entry.Spin, "Cog", cog, FrameMeshes.Material(FrameMeshes.CogName), new Vector3(0.6f, 0.9f, 0f));
                    body.localRotation = Quaternion.Euler(70f, 0f, 0f);
                    body.localScale = Vector3.one * 0.25f; // 0.9.36: bigger, it was easy to miss
                }

                var sparks = Fx.Sand(entry.Orbit.transform, "Sparkles", 0.6f, 18f, 0.05f, 0.05f, new Color(1.4f, 1.1f, 0.4f, 1f), ParticleSystemShapeType.Circle, 0.5f, speed: 0.4f);
                sparks.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                sparks.Play();
            }
            catch (Exception ex)
            {
                ModLog.ErrorThrottled("bt-haste-fx", ex, Time.unscaledTime, 30f);
            }

            // 0.9.36: the game's own fire-rate buff (networked to the player's own game, its own pickup effect); the
            // old per-spell edit only as a fallback, for this machine's own player
            entry.ViaGame = GameBuff.Apply(p.OwnerClientId, SpellConfig.HastePercent.Value, seconds);
            if (!entry.ViaGame) Boost(entry);
            Live.Add(entry);
            ModLog.Info(FormattableString.Invariant($"Borrowed Time: Haste on player {p.OwnerClientId} for {seconds:0.#} s: +{SpellConfig.HastePercent.Value:0}% cast speed {(entry.ViaGame ? "through the game's fire-rate buff" : $"on {entry.Boosted.Count} spell(s) (fallback)")}."));
        }

        public static void Tick(float now)
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                var e = Live[i];
                if (e.Player == null || e.Player.WasCollected || now >= e.Until)
                {
                    Unboost(e);
                    if (e.Orbit != null) UObject.Destroy(e.Orbit);
                    Live.RemoveAt(i);
                    continue;
                }

                if (e.Spin != null) e.Spin.localRotation = Quaternion.Euler(0f, now * 540f % 360f, 0f);
            }
        }

        private static void Boost(Entry e)
        {
            try
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || e.Player.OwnerClientId != nm.LocalClientId) return; // only this machine's own player
                var mgr = GameplayPlayerManager.Instance;
                GameplayPlayerIdentity? id = null;
                if (mgr?.Identities != null)
                    foreach (var i in mgr.Identities)
                        if (i != null && i.OwnerClientId == e.Player.OwnerClientId)
                            id = i;
                var dict = id?.stats?.attributeForSpells;
                if (dict == null) return;
                foreach (var kv in dict)
                {
                    var stat = kv.Value?.GetStat(StatType.FireRate);
                    if (stat == null) continue;
                    e.Boosted.Add((stat, stat.baseValue));
                    stat.baseValue *= 1f + SpellConfig.HastePercent.Value / 100f;
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("bt-haste", $"Borrowed Time: Haste couldn't change cast speed ({ex.Message}).");
            }
        }

        private static void Unboost(Entry e)
        {
            foreach (var (stat, before) in e.Boosted)
                if (stat != null)
                    stat.baseValue = before;
            e.Boosted.Clear();
        }
    }
}

/// <summary>
/// 0.9.36: the game's own timed stat buff (BuffApplier.ApplyStatBuff: an RPC to the player's own game, where its
/// PlayerBuffer adds a fire-rate modifier for the duration and its pickup buff effect plays). Host only.
/// </summary>
internal static class GameBuff
{
    private static BuffApplier? _applier;
    private static bool _logged;

    public static bool Available() => Find() != null;

    private static BuffApplier? Find()
    {
        if (_applier != null && !_applier.WasCollected) return _applier;
        _applier = null;
        if (!Searches.Allow("buff-applier")) return null;
        try
        {
            _applier = UObject.FindObjectOfType<BuffApplier>();
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("bt-buffapplier", $"Borrowed Time: the game's buff applier isn't reachable ({ex.Message}); Haste uses its fallback.");
        }

        if (!_logged)
        {
            _logged = true;
            ModLog.Info(_applier != null
                ? "Borrowed Time: Haste uses the game's own fire-rate buff (BuffApplier)."
                : "Borrowed Time: no game BuffApplier in this scene yet; Haste falls back to this machine's own player.");
        }

        return _applier;
    }

    public static bool Apply(ulong clientId, float percent, float seconds)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsServer || seconds <= 0f) return false;
        var a = Find();
        if (a == null) return false;
        try
        {
            a.ApplyStatBuff(clientId, StatType.FireRate, percent, seconds);
            return true;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-haste-buff", ex, Time.unscaledTime, 30f);
            return false;
        }
    }
}
