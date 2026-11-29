namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Game;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UObject = UnityEngine.Object;

/// <summary>
/// Borrowed Time's red upgrades in the game: who has which (<see cref="Stacks"/>), the test hotkeys, the offers, and
/// Insurance's teammate clocks. The clock rules themselves (Inheritance, Chain Reaction, the Last Grain freeze) live in
/// <see cref="ClockSystem"/>.
///
/// Offers: the game's own variant machinery. Three <c>SpellVariantData</c> made at run time (variants 201-203, which
/// the game doesn't use) for the host spell's configuration go into <c>ImprovementsManager.spellVariants</c> on every
/// peer (so a pick's RPC finds them), and their <c>SpellVariantItem</c>s go into this client's
/// <c>StoreItemDatabase.spellVariantItems</c> only while the local player is a Horatio (each client rolls its own
/// shop, so other characters' Orb never sees them). A pick then goes through the game (AddSpellVariant, its RPC,
/// PlayerStats), which counts the stacks and syncs them; <see cref="Stacks"/> reads them back.
/// Golden Volley is the Orb's own vanilla Burst variant (already offered for the Orb); Ctrl+4 adds it the same way.
/// </summary>
internal static class RedVariants
{
    private static readonly int[] Ours = { RedVariantMath.Inheritance, RedVariantMath.ChainReaction, RedVariantMath.Insurance };
    private static readonly Dictionary<(ulong, int), int> Grants = new();   // test hotkeys (mod side)
    private static readonly Dictionary<(ulong, int), int> Baseline = new(); // Ctrl+0: game stacks to ignore
    private static readonly Dictionary<int, SpellVariantData> Data = new();
    private static readonly Dictionary<int, SpellVariantItem> Items = new();
    private static StoreItemDatabase? _db;
    private static IntPtr _imList, _dbList;
    private static float _nextSync;
    private static string _banner = "";
    private static float _bannerUntil;

    public static string TitleKey(int v) => $"HourglassMage_BT_Variant{v}";

    public static string DescKey(int v) => $"HourglassMage_BT_Variant{v}_Description";

    /// <summary>Stacks of <paramref name="variant"/> for <paramref name="owner"/>: picked in the game + test grants.</summary>
    private static readonly Dictionary<(ulong, int), (int N, float At)> StackCache = new();

    public static int Stacks(ulong owner, int variant)
    {
        // read the game's list at most twice a second per owner and variant (GetSpellVariants allocates a list; Insurance
        // asks for every bolt every frame)
        float t = Time.unscaledTime;
        if (StackCache.TryGetValue((owner, variant), out var hit) && t - hit.At < 0.5f) return hit.N;
        int n = StacksNow(owner, variant);
        StackCache[(owner, variant)] = (n, t);
        return n;
    }

    private static int StacksNow(ulong owner, int variant)
    {
        Grants.TryGetValue((owner, variant), out int g);
        int game = 0;
        try
        {
            var id = Horatios.Get(owner);
            var list = id != null && id.stats != null ? id.stats.GetSpellVariants(Horatios.Host) : null;
            if (list != null)
                foreach (var v in list)
                    if ((int)v == variant)
                        game++;
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("bt-red-stacks", $"Borrowed Time: couldn't read spell variants ({ex.Message}).");
        }

        Baseline.TryGetValue((owner, variant), out int b);
        return Math.Min(RedVariantMath.MaxStacks(variant) + 5, Math.Max(0, game - b) + g);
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
                ModLog.ErrorThrottled("bt-red-store", ex, Time.unscaledTime, 60f);
            }
        }

        Insurance.Tick(now);
    }

    // ------------------------------------------------------------------ test hotkeys (Debug.Hotkey)

    private static void Hotkeys()
    {
        if (!ModConfig.DebugHotkey.Value) return;
        var k = Keyboard.current;
        if (k == null || !(k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed)) return;
        int v = k.digit1Key.wasPressedThisFrame ? RedVariantMath.Inheritance
            : k.digit2Key.wasPressedThisFrame ? RedVariantMath.ChainReaction
            : k.digit3Key.wasPressedThisFrame ? RedVariantMath.Insurance
            : k.digit4Key.wasPressedThisFrame ? 1000
            : k.digit0Key.wasPressedThisFrame ? -1 : -2;
        if (v == -2) return;
        Grant(v);
    }

    /// <summary>The hotkeys' work (also used by the self-test): 201-203 grants, 1000 = Golden Volley, -1 = clear all.</summary>
    public static void Grant(int v)
    {
        var nm = NetworkManager.Singleton;
        ulong me = nm != null ? nm.LocalClientId : 0UL;
        if (v == -1)
        {
            foreach (var o in Ours)
            {
                Grants.Remove((me, o));
                Baseline[(me, o)] = 0;
                StackCache.Clear();
                Baseline[(me, o)] = StacksNow(me, o); // what the game has now no longer counts
            }

            Say("Borrowed Time test: all red upgrades cleared (Golden Volley can't be removed from the game's stats).");
            return;
        }

        if (v == 1000)
        {
            try
            {
                var im = NetworkSingleton<ImprovementsManager>.Instance;
                if (im == null) throw new InvalidOperationException("no ImprovementsManager (not in a run)");
                im.AddSpellVariant(Horatios.Host, SpellVariant.Burst);
                Say($"Borrowed Time test: Golden Volley (the {Horatios.Host}'s vanilla Burst variant) added.");
            }
            catch (Exception ex)
            {
                Say($"Borrowed Time test: Golden Volley failed: {ex.Message}");
            }

            return;
        }

        Grants.TryGetValue((me, v), out int g);
        int have = Stacks(me, v);
        if (have >= RedVariantMath.MaxStacks(v))
        {
            Say($"Borrowed Time test: {RedVariantMath.Name(v)} is already at its maximum ({have}).");
            return;
        }

        Grants[(me, v)] = g + 1;
        StackCache.Clear();
        Say($"Borrowed Time test: {RedVariantMath.Name(v)} on (stacks {Stacks(me, v)}).");
    }

    private static void Say(string msg)
    {
        ModLog.Info(msg);
        _banner = msg;
        _bannerUntil = Time.unscaledTime + 3f;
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
        foreach (var v in Ours)
        {
            if (Data.TryGetValue(v, out var d) && d != null && !d.WasCollected) continue;
            d = ScriptableObject.CreateInstance(Il2CppInterop.Runtime.Il2CppType.Of<SpellVariantData>()).Cast<SpellVariantData>();
            d.name = "HourglassMage_BT_" + RedVariantMath.Name(v).Replace(" ", "");
            d.hideFlags = HideFlags.DontUnloadUnusedAsset;
            d.Configuration = hostCfg;
            d.SpellVariant = (SpellVariant)v;
            d.RepeatAmount = RedVariantMath.MaxStacks(v);
            d.UsesDynamicRepeatLogic = false;
            d.HideForSinglePlayer = v == RedVariantMath.Insurance; // teammates only
            d.StatModifiers = new Il2CppSystem.Collections.Generic.List<StaticStatModifier>();
            d.Parameters = new Il2CppSystem.Collections.Generic.List<Parameter>();
            d.TitleEntry = TitleKey(v);
            d.DescriptionEntry = DescKey(v);
            d.IsIncludedInDemo = true;
            d.Disabled = false;
            Data[v] = d;
            Items.Remove(v);
        }

        // every peer: the RPC of a pick has to find the data
        if (im.spellVariants.Pointer != _imList)
        {
            _imList = im.spellVariants.Pointer;
            foreach (var v in Ours)
                if (!im.spellVariants.Contains(Data[v]))
                    im.spellVariants.Add(Data[v]);
            ModLog.Info("Borrowed Time: red upgrades registered with the game's spell variants (Inheritance 201, Chain Reaction 202, Insurance 203).");
        }

        // this client's shop: only while the local player is a Horatio
        var db = Database();
        if (db == null || db.spellVariantItems == null) return;
        var list = db.spellVariantItems;
        bool want = Horatios.LocalHoratio != null;
        foreach (var v in Ours)
        {
            if (!Items.TryGetValue(v, out var it) || it == null)
                Items[v] = it = new SpellVariantItem(TitleKey(v), DescKey(v), Data[v]);
            bool has = list.Contains(it);
            if (want && !has) list.Add(it);
            else if (!want && has) list.Remove(it);
        }

        if (list.Pointer != _dbList)
        {
            _dbList = list.Pointer;
            ModLog.Info($"Borrowed Time: red upgrades {(want ? "offered in" : "kept out of")} this client's variant shop ({list.Count} variant cards).");
        }
    }

    private static StoreItemDatabase? Database()
    {
        if (_db != null && !_db.WasCollected) return _db;
        var sm = NetworkSingleton<StoreManager>.Instance;
        var f = sm != null ? sm.storeInventoryGeneratorFactory?.TryCast<StoreInventoryGeneratorFactory>() : null;
        _db = f?.storeItemDatabase?.TryCast<StoreItemDatabase>();
        return _db;
    }

    /// <summary>Our card for a variant (the self-test picks it through the game's ChooseSpellVariant).</summary>
    public static SpellVariantItem? Item(int v) => Items.TryGetValue(v, out var it) ? it : null;

    /// <summary>Self-test: the game's own count of a variant for the local player (no grants, no baseline).</summary>
    public static int GameStacks(int variant)
    {
        var me = Horatios.LocalHoratio;
        var list = me != null && me.stats != null ? me.stats.GetSpellVariants(Horatios.Host) : null;
        int n = 0;
        if (list != null)
            foreach (var v in list)
                if ((int)v == variant)
                    n++;
        return n;
    }

    /// <summary>Self-test: opens the variant shop for everyone (the game's own OfferStoreToAllPlayers).</summary>
    public static string DebugOfferShop()
    {
        try
        {
            SyncStore();
            var sm = NetworkSingleton<StoreManager>.Instance;
            if (sm == null) return "no StoreManager";
            sm.OfferStoreToAllPlayers(StoreType.Variant);
            return $"opened; our cards in the database: {(Database()?.spellVariantItems != null && Item(RedVariantMath.ChainReaction) != null && Database()!.spellVariantItems.Contains(Item(RedVariantMath.ChainReaction)!))}";
        }
        catch (Exception ex)
        {
            return "failed: " + ex.Message;
        }
    }

    /// <summary>Self-test: picks Chain Reaction through the game's StoreManager.ChooseSpellVariant (closes the shop).</summary>
    public static string DebugPickChain()
    {
        try
        {
            var sm = NetworkSingleton<StoreManager>.Instance;
            var it = Item(RedVariantMath.ChainReaction);
            if (sm == null || it == null) return "no StoreManager / card";
            sm.ChooseSpellVariant(it);
            return "ChooseSpellVariant(Chain Reaction) called";
        }
        catch (Exception ex)
        {
            return "failed: " + ex.Message;
        }
    }

    // ------------------------------------------------------------------ Insurance: teammate clocks

    internal static class Insurance
    {
        private sealed class Ally
        {
            public GameplayPlayer Player = null!;
            public ulong Owner;
            public float Start, Duration, LastHealth, Bank;
            public PocketWatch? Visual;
        }

        private static readonly List<Ally> Live = new();

        public static int Count => Live.Count;

        /// <summary>A bolt of <paramref name="owner"/> at <paramref name="at"/>: pins a clock on a teammate it passes.</summary>
        public static void BoltAt(ulong owner, Vector3 at, float now)
        {
            if (!ClockSystem.IsHost || Stacks(owner, RedVariantMath.Insurance) <= 0) return;
            var mgr = GameplayPlayerManager.Instance;
            if (mgr == null || mgr.AlivePlayers == null) return;
            foreach (var p in mgr.AlivePlayers)
            {
                if (p == null || p.OwnerClientId == owner) continue;
                var d = p.transform.position - at;
                d.y = 0f;
                if (d.sqrMagnitude > RedVariantMath.InsuranceReach * RedVariantMath.InsuranceReach) continue;
                bool already = false;
                foreach (var a in Live)
                    if (a.Player != null && a.Player.Pointer == p.Pointer)
                        already = true;
                if (already) continue;
                var hc = p.HealthContainer;
                Live.Add(new Ally
                {
                    Player = p, Owner = owner, Start = now, Duration = ClockSystem.Settings.ClockDuration,
                    LastHealth = hc != null ? hc.CurrentHealth : 0f, Visual = PocketWatch.Create(ElementLook.Gold),
                });
                ModLog.Info($"Borrowed Time: Insurance clock on teammate {p.OwnerClientId} (by {owner}).");
            }
        }

        public static void Tick(float now)
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                var a = Live[i];
                var hc = a.Player != null && !a.Player.WasCollected ? a.Player.HealthContainer : null;
                if (hc == null)
                {
                    a.Visual?.Vanish();
                    Live.RemoveAt(i);
                    continue;
                }

                float h = hc.CurrentHealth;
                if (h < a.LastHealth) a.Bank += a.LastHealth - h; // damage taken while the clock ticks
                a.LastHealth = h;
                float progress = (now - a.Start) / a.Duration;
                a.Visual?.Show(a.Player.transform.position + Vector3.up * 2.4f, Mathf.Clamp01(progress), 0.3f, now);
                if (progress < 1f) continue;
                if (a.Bank > 0f && h > 0f)
                {
                    try
                    {
                        hc.AddHealthFromPlayer(a.Bank, a.Owner);
                    }
                    catch (Exception ex)
                    {
                        ModLog.ErrorThrottled("bt-insurance", ex, Time.unscaledTime, 30f);
                    }
                }

                ModLog.Info($"Borrowed Time: Insurance on teammate {a.Player.OwnerClientId} paid back {a.Bank:0.#} health.");
                a.Visual?.Burst();
                Live.RemoveAt(i);
            }
        }
    }
}
