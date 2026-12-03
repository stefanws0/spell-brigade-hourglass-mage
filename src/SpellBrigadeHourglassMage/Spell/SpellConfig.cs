namespace SpellBrigadeHourglassMage.Spell;

using System;
using BepInEx.Configuration;

/// <summary>What the cog is painted with.</summary>
public enum FrameMaterialMode
{
    /// <summary>The Meshy model's own painted texture, in the Sawblade's lit shader.</summary>
    Meshy,

    /// <summary>The Sawblade's own painted gold texture, laid over the model.</summary>
    Sawblade,
}

/// <summary>The magic inside the cog's hole.</summary>
public enum FieldStyleMode
{
    /// <summary>The Sawblade's energy core (MagicCone swirl), as the Sawblade has it inside its ring.</summary>
    Swirl,

    /// <summary>The Dice's way: an opaque painted face whose emission glows.</summary>
    Dice,

    /// <summary>The Dice's glowing face with the Sawblade's swirl scrolling over it (the default).</summary>
    DiceSwirl,
}

/// <summary>Borrowed Time's settings: [BorrowedTime], [BorrowedTime.Wound] and [BorrowedTime.Visual].</summary>
internal static class SpellConfig
{
    public static ConfigEntry<bool> Enabled = null!;
    public static ConfigEntry<SpellType> HostSpell = null!;
    public static ConfigEntry<float> Cooldown = null!;
    public static ConfigEntry<int> Bolts = null!;
    public static ConfigEntry<float> BoltDamageFactor = null!;
    public static ConfigEntry<bool> DebugHotkey = null!;
    public static ConfigEntry<string> DebugWoundKey = null!;
    public static ConfigEntry<bool> VerboseLog = null!;

    public static ConfigEntry<float> WoundDuration = null!;
    public static ConfigEntry<float> WoundRecord = null!;
    public static ConfigEntry<float> WoundMaxDuration = null!;
    public static ConfigEntry<float> GrowAtFractionOfMaxHp = null!;
    public static ConfigEntry<float> TransferRadius = null!;
    public static ConfigEntry<bool> DarkRecordsCorruptedDamage = null!;
    public static ConfigEntry<bool> PayoutAsCrit = null!;
    public static ConfigEntry<WoundDotMode> DotMode = null!;
    public static ConfigEntry<bool> TickProcs = null!;
    public static ConfigEntry<TickFinishMode> TickFinish = null!;
    public static ConfigEntry<bool> LightningBouncesStick = null!;
    public static ConfigEntry<float> TickProcMin = null!, TickProcMax = null!;
    public static ConfigEntry<float> DotFraction = null!, DotInterval = null!;
    public static ConfigEntry<WoundMode> WoundModeSetting = null!;
    public static ConfigEntry<int> MaxTicks = null!, PopMinTicks = null!, PopFloorFullUntilLevel = null!, PopFloorGoneAtLevel = null!;
    public static ConfigEntry<int> ChainMaxBounces = null!;
    public static ConfigEntry<float> ChainFalloff = null!, ChainPopFloor = null!, ChainArrivalStrike = null!, ChainFuse = null!;
    public static ConfigEntry<bool> ChainSeekHealthy = null!;
    public static ConfigEntry<int> ChainFanOut = null!;
    public static ConfigEntry<bool> ChainCarriesOnDeath = null!, LightningArcCogs = null!;
    public static ConfigEntry<float> ArcCogScale = null!;
    public static ConfigEntry<int> SplitOnHit = null!, SplitGenerationsMax = null!, SizeMax = null!, BounceCount = null!;
    public static ConfigEntry<float> CritPerSize = null!, RadiusPerSize = null!, BounceDamageFactor = null!, TickDamagePerSize = null!, LateScalePerLevel = null!, LateScaleMax = null!;
    public static ConfigEntry<int> LateScaleFrom = null!;
    public static ConfigEntry<string> ElementProcScale = null!, ElementDamageScale = null!;
    public static ConfigEntry<bool> ExplosionBanks = null!, ElementScalesBoltHit = null!;
    public static ConfigEntry<float> SplitBoltScale = null!;
    public static ConfigEntry<bool> SplitHoming = null!;
    public static ConfigEntry<float> SplitScale = null!;

    public static ConfigEntry<float> BoltSize = null!, BoltVisualScale = null!;
    public static ConfigEntry<bool> SoftTrail = null!;

    /// <summary>0.9.23: the pop rolls a real crit (the size bonus included) instead of the shown-only crit of PayoutAsCrit.</summary>
    public static bool PopRollsCrit => true;
    public static ConfigEntry<float> LightningArcEvery = null!;
    public static ConfigEntry<float> BoltSpin = null!;
    public static ConfigEntry<float> StuckSizeMin = null!, StuckSizeMax = null!;
    public static ConfigEntry<float> CogGap = null!;
    public static ConfigEntry<FrameMaterialMode> FrameMaterial = null!;
    public static ConfigEntry<FieldStyleMode> FieldStyle = null!;
    public static ConfigEntry<bool> BoltVanillaCore = null!;
    public static ConfigEntry<float> EarthTickCooldown = null!, TickNearFullAt = null!;
    public static ConfigEntry<int> LightningTickBounces = null!;
    public static ConfigEntry<float> OtherPlayerTickWeight = null!;
    public static ConfigEntry<bool> AllyCog = null!;
    public static ConfigEntry<CogSyncMode>? CogSyncModeSetting;
    public static ConfigEntry<ClientDamageNumbers>? ClientDamageNumbersSetting;
    public static ConfigEntry<float> TickProcEvery = null!, TickPairFactor = null!, PopFactor = null!, PopBurstFactor = null!, PopBurstRadius = null!;
    public static ConfigEntry<bool> Sounds = null!;
    public static ConfigEntry<bool> PopShake = null!;
    public static ConfigEntry<string> SoundStick = null!, SoundHit = null!, SoundPop = null!;
    public static ConfigEntry<float> HitSoundVolume = null!, HitSoundsPerSecond = null!;
    public static ConfigEntry<float> HastePercent = null!, HasteSeconds = null!, HasteSoloSeconds = null!;
    public static ConfigEntry<float> Intensity = null!;

    public static void Init(ConfigFile cfg)
    {
        const string S = "BorrowedTime", W = "BorrowedTime.Wound", V = "BorrowedTime.Visual";
        Enabled = cfg.Bind(S, "Enabled", true,
            "Horatio starts every run with Borrowed Time. Off = he starts with Eugenie's spell, as before 0.7.0. Restart after changing.");
        HostSpell = cfg.Bind(S, "HostSpell", SpellType.Orb,
            "The game spell Borrowed Time is built on (its slot, projectile and upgrades; the game can't take new spell types). " +
            "Orb or Rifle. Every co-op player must use the same value. Restart after changing.");
        Cooldown = cfg.Bind(S, "Cooldown", 3.4f,
            new ConfigDescription("Seconds between casts at base Cast Speed (0.9.22: 3.4, was 4).", new AcceptableValueRange<float>(0.2f, 30f)));
        Bolts = cfg.Bind(S, "Bolts", 1,
            new ConfigDescription("Cogs per cast at base Projectiles.", new AcceptableValueRange<int>(1, 10)));
        BoltDamageFactor = cfg.Bind(S, "BoltDamageFactor", 0.5f,
            new ConfigDescription("A cog's own hit damage as a share of the host spell's base damage (0.5 = half a basic projectile).", new AcceptableValueRange<float>(0f, 5f)));
        DebugHotkey = cfg.Bind(S, "DebugHotkey", false,
            "For testing (host only, playing Horatio): Ctrl+DebugWoundKey (Ctrl+K) sticks a wound on the 6 enemies nearest to you right away.");
        DebugWoundKey = cfg.Bind(S, "DebugWoundKey", WoundHotkey.Default,
            "0.9.29: the key that, with Ctrl and DebugHotkey on, wounds the 6 nearest enemies (a Unity Input System key name). It was B, which the Health Bars mod's Ctrl+B also uses; B is moved to K.");
        var wk = WoundHotkey.Migrate(DebugWoundKey.Value);
        if (wk != DebugWoundKey.Value) DebugWoundKey.Value = wk;
        VerboseLog = cfg.Bind(S, "VerboseLog", false, "Log every stick, record and pop (a lot) to the mod's log file.");

        WoundDuration = cfg.Bind(W, "Duration", 4f,
            new ConfigDescription("Seconds a stuck cog records before it pops, at base Lifetime (the Lifetime stat scales it). 0.9.22: 4 (was 3), so more hits count before the pop.", new AcceptableValueRange<float>(0.5f, 30f)));
        WoundRecord = cfg.Bind(W, "Record", 0.4f,
            new ConfigDescription("Share of ALL damage the wounded enemy takes (any player, any source) that the cog records and pays out at the pop.", new AcceptableValueRange<float>(0f, 5f)));
        WoundMaxDuration = cfg.Bind(W, "MaxDuration", 5f,
            new ConfigDescription("A new cog on a wounded enemy adds 1 s to its wound instead of sticking a second one, up to this.", new AcceptableValueRange<float>(0.5f, 60f)));
        GrowAtFractionOfMaxHp = cfg.Bind(W, "GrowAtFractionOfMaxHp", 0.5f,
            new ConfigDescription("Recorded damage (as a share of the enemy's max health) at which the stuck cog is fully grown and spinning fastest.", new AcceptableValueRange<float>(0.01f, 10f)));
        TransferRadius = cfg.Bind(W, "TransferRadius", 3f,
            new ConfigDescription("When the wounded enemy dies first, the recording goes to the nearest enemy within this many metres (else it's lost).", new AcceptableValueRange<float>(0f, 20f)));

        WoundModeSetting = cfg.Bind(W, "Mode", WoundMode.HitTicks,
            "How a wound counts its payout: HitTicks (every hit on the enemy, from anyone, adds one tick of the cog's own damage, " +
            "up to MaxTicks) or PercentOfDamage (Record x all the damage it takes).");
        MaxTicks = cfg.Bind(W, "MaxTicks", 10,
            new ConfigDescription("HitTicks: the most hits a wound counts.", new AcceptableValueRange<int>(1, 100)));
        PopMinTicks = cfg.Bind(W, "PopMinTicks", 7,
            new ConfigDescription("0.9.17 (early game): HitTicks: a cog's pop pays at least this many ticks (its Chain bounces don't), " +
                                  "however few hits it counted. Early only Borrowed Time hits an enemy, so a cog popped for about one bolt; " +
                                  "with several spells hitting, pops reach their ticks anyway. 0 = off (0.9.16 and before).", new AcceptableValueRange<int>(0, 100)));
        PopFloorFullUntilLevel = cfg.Bind(W, "PopFloorFullUntilLevel", 100,
            new ConfigDescription("0.9.17: PopMinTicks applies in full up to this party level... (0.9.22: 100 = the whole run; was 6)", new AcceptableValueRange<int>(0, 100)));
        PopFloorGoneAtLevel = cfg.Bind(W, "PopFloorGoneAtLevel", 100,
            new ConfigDescription("...and fades out linearly to nothing at this party level, so only the early game gets it.", new AcceptableValueRange<int>(1, 100)));
        DotMode = cfg.Bind(W, "DotMode", WoundDotMode.TicksPlusPop,
            "Damage while the cog is stuck: TicksPlusPop (a small hit every DotInterval and the full pop), GrowingTicks (the small hits " +
            "grow +20 % per counted tick; the pop pays half), TicksOnly (only the growing small hits) or PopOnly (only the pop).");
        TickProcs = cfg.Bind(W, "TickProcs", true,
            "0.9.6: each small hit while stuck sets off a mini element effect (a small burn, chill, one Lightning arc, poison, a capped corruption, an Earth crack; Air nothing), growing with the cog's fill.");
        LightningBouncesStick = cfg.Bind(W, "LightningBouncesStick", false,
            "0.9.11: whether the game's own Lightning chain bounces from a bolt's hit stick cogs too (off: only the bolt's direct hit sticks one; bounces still add ticks to existing wounds).");
        TickFinish = cfg.Bind(W, "TickFinishMode", TickFinishMode.Always,
            "0.9.10: how far the tick procs may go. Capped: Dark ticks stop at half the corruption threshold, Ice ticks only chill. " +
            "NearFull: as Capped below 70 % fill; from 70 % Dark ticks may corrupt fully and Ice ticks have an 8 % freeze chance (half the vanilla " +
            "freeze, its immunity respected). Always: no Dark cap, the 8 % freeze from any fill.");
        EarthTickCooldown = cfg.Bind(W, "EarthTickCooldown", 1.0f,
            new ConfigDescription("0.9.22: the least time between two Earth tick cracks on the same enemy, in seconds (0.9.14-0.9.21: 1.5; 0.9.7-0.9.13: 1.0).", new AcceptableValueRange<float>(0.5f, 10f)));
        TickNearFullAt = cfg.Bind(W, "TickNearFullAt", 0.7f,
            new ConfigDescription("0.9.21: TickFinishMode NearFull's threshold: from this fill Dark ticks may corrupt fully and Ice ticks may freeze.", new AcceptableValueRange<float>(0f, 1f)));
        LightningTickBounces = cfg.Bind(W, "LightningTickBounces", 2,
            new ConfigDescription("0.9.22: how many ricochets a Lightning tick's chain makes (2 = vanilla Lightning's NumberOfLightningRicochets; 0.9.21: 1). The proc tagging stops any chain beyond.", new AcceptableValueRange<int>(1, 4)));
        TickProcEvery = cfg.Bind(W, "TickProcEvery", 0f,
            new ConfigDescription("0.9.22: the least time between two Lightning, Acid or Air tick procs of one wound, in seconds (0 = every tick; 0.9.6-0.9.21: 1).", new AcceptableValueRange<float>(0f, 5f)));
        TickPairFactor = cfg.Bind(W, "TickPairFactor", 1.0f,
            new ConfigDescription("0.9.22: a pair combo's tick procs: each of its two elements at this x the single's strength (0.9.6-0.9.21: 0.7).", new AcceptableValueRange<float>(0f, 2f)));
        PopBurstFactor = cfg.Bind(W, "PopBurstFactor", 0.27f,
            new ConfigDescription("0.9.23: with the red Explosion only (Stefan): the pop's area burst: every other enemy within PopBurstRadius (+RadiusPerSize per size step) takes this x the pop (one hit of the cast's element, tagged: " +
                                  "it sticks no cog and counts no tick by itself) and its own cog, if it has one, gains 1 tick. 0 = no burst.", new AcceptableValueRange<float>(0f, 2f)));
        PopBurstRadius = cfg.Bind(W, "PopBurstRadius", 1f,
            new ConfigDescription("0.9.22: the pop's area burst radius, in metres.", new AcceptableValueRange<float>(0f, 10f)));
        PopFactor = cfg.Bind(W, "PopFactor", 1.0f,
            new ConfigDescription("0.9.22: the pop pays this x its ticks x the cog's damage (paying for the loosened tick procs).", new AcceptableValueRange<float>(0f, 3f)));
        OtherPlayerTickWeight = cfg.Bind(W, "OtherPlayerTickWeight", 0.5f,
            new ConfigDescription("0.9.22 co-op: how much of a tick a teammate's hit adds to a cog (1 = a whole tick, as the owner's own hits). Part ticks add up.", new AcceptableValueRange<float>(0f, 1f)));
        AllyCog = cfg.Bind(W, "AllyCog", true,
            "0.9.31 co-op: with friendly fire on, a Borrowed Time bolt that hurts a teammate sticks a cog in them like in an enemy (it records, ticks and pops on them through the game's friendly-fire damage). With friendly fire off, or when the bolt heals teammates instead, nothing changes. Never on Horatio himself.");
        ClientDamageNumbersSetting = cfg.Bind("Net", "ClientDamageNumbers", ClientDamageNumbers.Mod,
            "0.9.31 co-op (host): damage numbers for clients. The game shows a number on each machine for the hits that machine simulates; the cogs' own hits (small hits, pops, Chain arrivals, Explosion, element procs) happen only on the host, so their numbers are sent. Mod: those. All: also every Borrowed Time bolt hit as the host saw it (clients may see some twice). Off: none.");
        CogSyncModeSetting = cfg.Bind("Net", "CogSyncMode", CogSyncMode.Delta,
            "0.9.31: how the host sends the stuck cogs to clients. Delta: plants and pops at once, ticks as small unreliable events, the full state only when it changed (at most 5 a second, a keep-alive every 1.5 s, nothing without cogs). Legacy: the full state 10 times a second, reliable (0.9.22-0.9.30).");
        TickProcMin = cfg.Bind(W, "TickProcMin", 1.0f,
            new ConfigDescription("The tick procs' strength at an empty cog (x the small hit's damage). 0.9.22: 1 = full strength from the first tick (was 0.5).", new AcceptableValueRange<float>(0f, 3f)));
        TickProcMax = cfg.Bind(W, "TickProcMax", 1.0f,
            new ConfigDescription("The tick procs' strength at a full cog (raise to 1.5 first if it feels flat).", new AcceptableValueRange<float>(0f, 3f)));
        DotFraction = cfg.Bind(W, "DotFraction", 0.2f,
            new ConfigDescription("Each small hit while stuck = this x the cog's own hit damage.", new AcceptableValueRange<float>(0f, 5f)));
        DotInterval = cfg.Bind(W, "DotInterval", 0.5f,
            new ConfigDescription("Seconds between the small hits while the cog is stuck.", new AcceptableValueRange<float>(0.05f, 10f)));
        PayoutAsCrit = cfg.Bind(W, "PayoutAsCrit", true,
            "The pop's hit shows the game's own crit number: it is sent as a certain crit whose crit damage is cancelled out, so the amount stays the same.");
        DarkRecordsCorruptedDamage = cfg.Bind(W, "DarkRecordsCorruptedDamage", true,
            "Dark: while a wounded enemy is corrupted, the damage it deals to other enemies is recorded into its own wound too.");

        ChainMaxBounces = cfg.Bind("BorrowedTime.Chain", "MaxBounces", 2,
            new ConfigDescription("Chain upgrade: how many times a popped cog bounces on to a new enemy (Overkill jumps don't count).", new AcceptableValueRange<int>(0, 10)));
        ChainFalloff = cfg.Bind("BorrowedTime.Chain", "Falloff", 0.6f,
            new ConfigDescription("Chain upgrade: each bounce records this times what the one before it did (0.9.23: 0.6, was 0.75).", new AcceptableValueRange<float>(0f, 2f)));
        ChainPopFloor = cfg.Bind("BorrowedTime.Chain", "PopFloor", 1f,
            new ConfigDescription("0.9.29 (Stefan: each red about x1.3; Chain measured x1.0 at level 16): a bounce's cog pops for at least this share of " +
                                  "the first pop's floor (Wound.PopMinTicks), times its Falloff scale. 0 = no floor for bounces (before 0.9.29).", new AcceptableValueRange<float>(0f, 2f)));
        ChainArrivalStrike = cfg.Bind("BorrowedTime.Chain", "ArrivalStrike", 0.85f,
            new ConfigDescription("0.9.29 (Stefan: Chain is the favourite, make it pull its weight): each bounce hits on arrival for this times the bolt's damage, " +
                                  "times its Falloff scale and the element's factor (the element's effect included). 0 = no hit, the cog only (before 0.9.29).", new AcceptableValueRange<float>(0f, 5f)));
        ChainSeekHealthy = cfg.Bind("BorrowedTime.Chain", "SeekHealthy", true,
            "0.9.29: a bounce goes to the enemy in range with the most health left that has no cog (one under 15 % of its health only when nothing else is there), not the nearest.");
        ChainFuse = cfg.Bind("BorrowedTime.Chain", "Fuse", 1f,
            new ConfigDescription("0.9.29: a bounce's cog pops after this many seconds (a fast cascade: pop, zap, pop), at most its normal wound time. 0 = the normal wound time.", new AcceptableValueRange<float>(0f, 10f)));
        ChainFanOut = cfg.Bind("BorrowedTime.Chain", "FanOut", 2,
            new ConfigDescription("0.9.23 (Stefan: cogs should spread): a popped cog bounces on to this many nearest enemies without a cog (1 = one, as before 0.9.23). " +
                                  "With MaxBounces 2 a cast makes up to 1 + 2 + 4 = 7 cogs.", new AcceptableValueRange<int>(1, 4)));
        ChainCarriesOnDeath = cfg.Bind("BorrowedTime.Chain", "CarriesOnDeath", true,
            "0.9.23: with Chain, a wounded enemy that dies early hands its cog on to the nearest enemy without one (keeping its ticks, a fresh timer), as Overkill does, instead of popping at once.");
        LightningArcCogs = cfg.Bind(W, "LightningArcCogs", true,
            "0.9.23 option B: a Lightning tick arc plants a small cog on each enemy it jumps to that has none (ArcCogScale as much, no pop floor). " +
            "Those cogs never plant more and never chain. With it, PopBurstFactor about 0.1.");
        SizeMax = cfg.Bind(W, "SizeMax", 5,
            new ConfigDescription("0.9.23 (Stefan: the cogs are the attack): every Borrowed Time hit (the bolt, its bounces, Chain, the tick arcs) puts a cog on an enemy " +
                                  "or grows its cog one size step, up to this.", new AcceptableValueRange<int>(1, 20)));
        CritPerSize = cfg.Bind(W, "CritPerSize", 0.05f,
            new ConfigDescription("0.9.23: extra crit chance on a cog's ticks and pop per size step above 1 (0.05 = +5 %).", new AcceptableValueRange<float>(0f, 1f)));
        TickDamagePerSize = cfg.Bind(W, "TickDamagePerSize", 0.15f,
            new ConfigDescription("0.9.23 (Stefan): a bigger cog's small hits do more: +this per size step above 1 (0.15 = +15 %; size 5 = +60 %).", new AcceptableValueRange<float>(0f, 2f)));
        LateScalePerLevel = cfg.Bind(W, "LateScalePerLevel", 0.1f,
            new ConfigDescription("0.9.23 (balance: it fell behind late): the wounds' damage (ticks, pop, bounces) grows this much per party level above LateScaleFrom.", new AcceptableValueRange<float>(0f, 1f)));
        ExplosionBanks = cfg.Bind(W, "ExplosionBanks", true,
            "0.9.23 (Explosion measured below the base at level 16: its blasts killed wounded neighbours, popping their cogs early for less): " +
            "the Explosion's blast banks into a neighbour's cog instead of hitting it (the cog grows a size step and gains the blast's worth in ticks); " +
            "neighbours without a cog take the hit as before.");
        ElementDamageScale = cfg.Bind(W, "ElementDamageScale", "1=1.09;2=1.11;4=0.97;5=1.5;6=1.04;7=1.06;8=0.82;9=0.96;10=1.13;11=1.19;13=1.08;15=0.99;16=0.97;17=0.96;18=0.97;19=0.98;20=1.2;101=1.01;102=1.27;103=1.11;104=1.18;105=1.01;106=0.96;107=1.11;108=1.07;110=0.97;111=0.89;112=0.99;113=1.15;114=1.08;115=1.21",
            "0.9.23 (balance matrix with a no-element control before every element, packs at level 10): a per-element factor on the wound's damage " +
            "(0.9.27: and on the bolt hit, see ElementScalesBoltHit; measured with the bolt infused too and kept as measured) " +
            "(small hits, tick procs, bounces, pop), element=factor; unlisted = 1. Targets vs a plain cog: singles 1.1-1.35x, doubles and pairs (two infusions) 1.4-1.7x, " +
            "Lightning pairs at the top; only pairs above ~1.8x trimmed (FireLightning and AirLightning measured ~3x, DarkLightning 2.3x, AcidFire 2.5x, EarthAir, " +
            "EarthLightning, LightningDouble ~2x, DarkDouble 1.9x), the weak ones lifted (EarthDouble 0.5x, FireDouble/IceDouble/DarkIce ~0.75x).");
        SplitBoltScale = cfg.Bind(W, "SplitBoltScale", 0.12f,
            new ConfigDescription("0.9.29 (Stefan: Borrowed Time with its reds ~8000 dps at level 16, just above Reginald): the vanilla Split red's child " +
                                  "bolts of a Horatio hit for this share and plant cogs of this size scale, and don't throw the bounce (1 = as the main bolt, bounce included).", new AcceptableValueRange<float>(0f, 2f)));
        SplitHoming = cfg.Bind(W, "SplitHoming", false,
            "0.9.29 option (Split redesign, not chosen yet): a Split red's child bolts of Horatio turn towards the enemies without a cog nearest to " +
            "their own direction (at most 90 degrees off), each to its own, instead of flying at the fixed +-45 degrees.");
        ElementScalesBoltHit = cfg.Bind(W, "ElementScalesBoltHit", true,
            "0.9.27 (FireLightning didn't follow its factor: most of its damage is the game's burn and chain from the bolt hit): ElementDamageScale also " +
            "multiplies Borrowed Time's own bolt hit, before the game removes health and runs the element's effects, so the hit, its burn and its chain " +
            "scale too. The 0.9.27 map was rebased for this (each factor now covers all of a combo's damage). Off = 0.9.26 behaviour (wound damage only).");
        ElementProcScale = cfg.Bind(W, "ElementProcScale", "",
            "Superseded by ElementDamageScale and ignored since 0.9.23 (was: the tick procs' strength per element). " +
            "FireLightning (5) measured 3.7x, DarkDouble (16) 2.3x, DarkFire (17) 1.9x, DarkLightning (18) 1.7x, AcidFire (8) 1.6x, AirLightning (111) 1.5x, " +
            "AcidDark (19) and IceLightning (14) 1.45x.");
        LateScaleMax = cfg.Bind(W, "LateScaleMax", 1.7f,
            new ConfigDescription("0.9.23: the most the late-run scale may reach (1.7 = +70 %, from party level 17 with 0.1 per level).", new AcceptableValueRange<float>(1f, 5f)));
        LateScaleFrom = cfg.Bind(W, "LateScaleFrom", 10,
            new ConfigDescription("0.9.23: the party level from which LateScalePerLevel applies.", new AcceptableValueRange<int>(0, 100)));
        RadiusPerSize = cfg.Bind(W, "RadiusPerSize", 0.4f,
            new ConfigDescription("0.9.23: the pop burst's radius grows this many metres per size step above 1 (from PopBurstRadius).", new AcceptableValueRange<float>(0f, 5f)));
        BounceCount = cfg.Bind(W, "BounceCount", 2,
            new ConfigDescription("0.9.23: the thrown cog bounces on from the enemy it hits to this many more, one after another (like a Lightning chain); each bounce is a hit.", new AcceptableValueRange<int>(0, 6)));
        BounceDamageFactor = cfg.Bind(W, "BounceDamageFactor", 0.35f,
            new ConfigDescription("0.9.23: a bounce's hit, x the cog's damage.", new AcceptableValueRange<float>(0f, 3f)));
        SplitOnHit = cfg.Bind(W, "SplitOnHit", 0,
            new ConfigDescription("0.9.23 (Stefan): when a thrown cog (or the +1 cog) sticks in a fresh enemy, this many smaller cogs spring out of it to the " +
                                  "nearest enemies without a cog within 6 m and stick there. They never split again. 0 = off.", new AcceptableValueRange<int>(0, 4)));
        SplitScale = cfg.Bind(W, "SplitScale", 0.4f,
            new ConfigDescription("0.9.23: what a split cog pays (its ticks, small hits and pop), x the cog it sprang from (0.5, 0.25, ... per generation).", new AcceptableValueRange<float>(0f, 2f)));
        SplitGenerationsMax = cfg.Bind(W, "SplitGenerationsMax", 3,
            new ConfigDescription("0.9.23: how often the +1 Split red upgrade can be picked; each pick lets split cogs split once more (2 splits: 7, 15, 31 cogs a hit).", new AcceptableValueRange<int>(0, 6)));
        ArcCogScale = cfg.Bind(W, "ArcCogScale", 0.5f,
            new ConfigDescription("0.9.23: what an arc-planted cog pays, x a normal cog.", new AcceptableValueRange<float>(0f, 2f)));

        SoftTrail = cfg.Bind(V, "SoftTrail", false,
            "0.9.23 (Stefan: the streak glows completely): the thrown cog's streak as a soft, alpha-blended trail in the element's colour " +
            "(the vanilla trail's own shape, not additive, so it never blows out), with the cog itself as the solid core. Off: the vanilla Sawblade trail.");
        LightningArcEvery = cfg.Bind(W, "LightningArcEvery", 0f,
            new ConfigDescription("0.9.23: the least time between two Lightning tick arcs of one wound, in seconds, on top of TickProcEvery (0 = every tick). " +
                                  "With LightningTickBounces 1 it tones the tick arcs down.", new AcceptableValueRange<float>(0f, 5f)));
        BoltVisualScale = cfg.Bind(V, "BoltVisualScale", 1.3f,
            new ConfigDescription("0.9.20: how much bigger the thrown cog is DRAWN than BoltSize (its hitbox and damage don't change; review: it read at 40 % of the buzzsaw's size).",
                new AcceptableValueRange<float>(0.5f, 3f)));
        BoltSize = cfg.Bind(V, "BoltSize", 0.78f,
            new ConfigDescription("Diameter of the spinning cogwheel in metres.", new AcceptableValueRange<float>(0.2f, 2f)));
        BoltSpin = cfg.Bind(V, "BoltSpin", WoundMath.CogSpin,
            new ConfigDescription("How fast the thrown cog spins, in degrees per second (432 = the vanilla Sawblade's blades).",
                new AcceptableValueRange<float>(0f, 3000f)));
        StuckSizeMin = cfg.Bind(V, "StuckSizeMin", 0.5f,
            new ConfigDescription("Diameter of a fresh wound's cog over an enemy, in metres.", new AcceptableValueRange<float>(0.1f, 3f)));
        StuckSizeMax = cfg.Bind(V, "StuckSizeMax", 1.0f,
            new ConfigDescription("Diameter of the wound's cog at the most ticks, in metres (it grows with every tick).", new AcceptableValueRange<float>(0.1f, 3f)));
        CogGap = cfg.Bind(V, "CogGap", 0.3f,
            new ConfigDescription("Gap between the bottom of the wound's cog and the top of the enemy's visible model, in metres (it follows the model: tall enemies, Air's lift).",
                new AcceptableValueRange<float>(-1f, 3f)));
        FrameMaterial = cfg.Bind(V, "FrameMaterial", FrameMaterialMode.Meshy,
            "What the cog is painted with: Meshy (its own painted texture in the game's lit Sawblade shader) or Sawblade (the Sawblade's own painted gold).");
        BoltVanillaCore = cfg.Bind(V, "BoltVanillaCore", true,
            "Unused since 0.9.17 (kept for old configs): the thrown and the stuck cog are one cog with the vanilla Sawblade's layers " +
            "(its energy core and rim swirl, in the element's own materials), always on.");
        FieldStyle = cfg.Bind(V, "FieldStyle", FieldStyleMode.DiceSwirl,
            "The magic inside the cog's hole: DiceSwirl (a glowing face with the Sawblade's swirl over it), Dice or Swirl.");
        Intensity = cfg.Bind(V, "Intensity", 1f,
            new ConfigDescription("How strongly the wound and pop effects are drawn (0 = invisible).", new AcceptableValueRange<float>(0f, 2f)));
        PopShake = cfg.Bind(V, "PopShake", true, "A small screen shake (the game's own) when a wound pops with 7 or more ticks.");
        Sounds = cfg.Bind(S, "Sounds", true, "Game sounds for Borrowed Time: the cog sticking, its hit, the pop.");
        SoundStick = cfg.Bind(S, "StickSound", "timertick", "FMOD event when a cog sticks (words that must all be in the event path, or a full event:/ path; logged).");
        SoundHit = cfg.Bind(S, "HitSound", "buzzsaw impact", "FMOD event for a stuck cog's small hit (0.9.32: back, soft and rate-limited).");
        HitSoundVolume = cfg.Bind(S, "HitSoundVolume", 0.5f, "0.9.32: volume of the cogs' small-hit sound (0..1; the bolt's own hit is the game's, at full).");
        HitSoundsPerSecond = cfg.Bind(S, "HitSoundsPerSecond", 4f, "0.9.32: at most this many small-hit sounds a second over all cogs (the closest cog first); 0 = none.");
        SoundPop = cfg.Bind(S, "PopSound", "bell detonate", "FMOD event for the pop.");
        // 0.9.36: Haste through the game's own buff (the one the super pickups use)
        HastePercent = cfg.Bind(S, "HastePercent", 25f, "0.9.36: the Haste red's cast speed bonus in percent (the game's own fire-rate buff, as the super pickups give).");
        HasteSeconds = cfg.Bind(S, "HasteSeconds", 3f, "0.9.36: how long a teammate hit by Haste's cog keeps the bonus.");
        HasteSoloSeconds = cfg.Bind(S, "HasteSoloSeconds", 4.5f, "0.9.36: solo, how long a pop hastes Horatio (never shorter than one cast interval plus 0.5 s, so it always covers the next cast).");

        // 0.7.24 (Stefan: too many casts): 2.5 s -> 4 s between casts; a value he set himself stays
        if (Math.Abs(Cooldown.Value - 2.5f) < 0.001f) Cooldown.Value = 4f;
        if (Math.Abs(BoltSize.Value - 0.6f) < 0.001f) BoltSize.Value = 0.78f;
    }

    public static BorrowedTimeSettings Settings() => new()
    {
        Cooldown = Cooldown.Value,
        Bolts = Bolts.Value,
        BoltDamageFactor = BoltDamageFactor.Value,
        WoundDuration = WoundDuration.Value,
        WoundRecord = WoundRecord.Value,
        WoundMaxDuration = WoundMaxDuration.Value,
        GrowAtFractionOfMaxHp = GrowAtFractionOfMaxHp.Value,
        TransferRadius = TransferRadius.Value,
        Mode = WoundModeSetting.Value,
        DotMode = DotMode.Value,
        DotFraction = DotFraction.Value,
        DotInterval = DotInterval.Value,
        MaxTicks = MaxTicks.Value,
    };
}
