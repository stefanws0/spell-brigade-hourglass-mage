namespace SpellBrigadeHourglassMage.Spell;

using System;

using BepInEx.Configuration;

/// <summary>What the watch case and the cog are painted with.</summary>
public enum FrameMaterialMode
{
    /// <summary>The Meshy models' own painted texture, in the Sawblade's lit shader with a matching glow map.</summary>
    Meshy,

    /// <summary>The Sawblade's own painted gold texture, laid over the models.</summary>
    Sawblade,
}

/// <summary>The magic inside the frames (the watch face, the cog's hole).</summary>
public enum FieldStyleMode
{
    /// <summary>The Sawblade's energy core (MagicCone swirl), as the Sawblade has it inside its ring.</summary>
    Swirl,

    /// <summary>The Dice's way: an opaque painted face whose emission glows.</summary>
    Dice,

    /// <summary>The Dice's glowing face with the Sawblade's swirl scrolling over it (the default).</summary>
    DiceSwirl,
}


/// <summary>Borrowed Time's settings, in the mod's config file under [BorrowedTime] and [BorrowedTime.Visual].</summary>
internal static class SpellConfig
{
    public static ConfigEntry<bool> Enabled = null!;
    public static ConfigEntry<SpellType> HostSpell = null!;
    public static ConfigEntry<float> Cooldown = null!;
    public static ConfigEntry<int> Bolts = null!;
    public static ConfigEntry<float> BoltDamageFactor = null!;
    public static ConfigEntry<float> ClockDuration = null!;
    public static ConfigEntry<float> BankShare = null!;
    public static ConfigEntry<float> BankCapMultiplier = null!;
    public static ConfigEntry<float> SplashShare = null!;
    public static ConfigEntry<float> SplashRadius = null!;
    public static ConfigEntry<bool> DebugHotkey = null!;
    public static ConfigEntry<bool> VerboseLog = null!;

    public static ConfigEntry<bool> ShowClocks = null!;
    public static ConfigEntry<float> ClockSize = null!;
    public static ConfigEntry<float> BoltSize = null!;
    public static ConfigEntry<float> BoltSpin = null!;
    public static ConfigEntry<float> WatchSize = null!;
    public static ConfigEntry<FrameMaterialMode> FrameMaterial = null!;
    public static ConfigEntry<FieldStyleMode> FieldStyle = null!;
    public static ConfigEntry<bool> Sounds = null!;
    public static ConfigEntry<string> SoundPin = null!, SoundHit = null!, SoundTick = null!, SoundBurst = null!;
    public static ConfigEntry<float> ClockHeight = null!;
    public static ConfigEntry<float> WatchGap = null!;
    public static ConfigEntry<float> Intensity = null!;

    public static void Init(ConfigFile cfg)
    {
        const string S = "BorrowedTime", V = "BorrowedTime.Visual";
        Enabled = cfg.Bind(S, "Enabled", true,
            "Horatio starts every run with Borrowed Time. Off = he starts with Eugenie's spell, as before 0.7.0. Restart after changing.");
        HostSpell = cfg.Bind(S, "HostSpell", SpellType.Orb,
            "The game spell Borrowed Time is built on (its slot, projectile and upgrades; the game can't take new spell types). " +
            "Orb or Rifle. Every co-op player must use the same value. Restart after changing.");
        Cooldown = cfg.Bind(S, "Cooldown", 4f,
            new ConfigDescription("Seconds between casts at base Cast Speed.", new AcceptableValueRange<float>(0.2f, 30f)));
        Bolts = cfg.Bind(S, "Bolts", 1,
            new ConfigDescription("Bolts per cast at base Projectiles.", new AcceptableValueRange<int>(1, 10)));
        BoltDamageFactor = cfg.Bind(S, "BoltDamageFactor", 0.5f,
            new ConfigDescription("Bolt hit damage as a share of the host spell's base damage (0.5 = half a basic projectile).", new AcceptableValueRange<float>(0f, 5f)));
        ClockDuration = cfg.Bind(S, "ClockDuration", 3f,
            new ConfigDescription("Seconds from pin to burst at base Lifetime (the Lifetime stat scales it).", new AcceptableValueRange<float>(0.5f, 30f)));
        BankShare = cfg.Bind(S, "BankShare", 0.4f,
            new ConfigDescription("Share of all damage the clocked enemy takes (from any player or source) that goes into the bank.", new AcceptableValueRange<float>(0f, 5f)));
        BankCapMultiplier = cfg.Bind(S, "BankCapMultiplier", 5f,
            new ConfigDescription("Bank cap = this x the enemy's max health when it was clocked.", new AcceptableValueRange<float>(0f, 100f)));
        SplashShare = cfg.Bind(S, "SplashShare", 0.5f,
            new ConfigDescription("Share of the bank that enemies near the clocked one take in the burst.", new AcceptableValueRange<float>(0f, 5f)));
        SplashRadius = cfg.Bind(S, "SplashRadius", 2.5f,
            new ConfigDescription("Burst splash radius in metres at base Size (the Size stat scales it).", new AcceptableValueRange<float>(0f, 20f)));
        DebugHotkey = cfg.Bind(S, "DebugHotkey", false,
            "For testing (host only, playing Horatio): Ctrl+B pins a clock on the 6 enemies nearest to you right away.");
        VerboseLog = cfg.Bind(S, "VerboseLog", false, "Log every pin, bank and burst (a lot) to the mod's log file.");

        ShowClocks = cfg.Bind(V, "ShowClocks", true, "Draw the gold clock above every clocked enemy (host only for now).");
        ClockSize = cfg.Bind(V, "ClockSize", 0.9f,
            new ConfigDescription("Diameter of the clock above the enemy in metres.", new AcceptableValueRange<float>(0.2f, 4f)));
        BoltSize = cfg.Bind(V, "BoltSize", 0.78f,
            new ConfigDescription("Diameter of the spinning cogwheel bolt in metres.", new AcceptableValueRange<float>(0.2f, 2f)));
        BoltSpin = cfg.Bind(V, "BoltSpin", WatchMath.CogSpin,
            new ConfigDescription("How fast the cogwheel bolt spins, in degrees per second (432 = the vanilla Sawblade's blades).",
                new AcceptableValueRange<float>(0f, 3000f)));
        WatchSize = cfg.Bind(V, "WatchSize", 0.77f,
            new ConfigDescription("Diameter of the pocket watch above a clocked enemy, in metres (about half an enemy's width).", new AcceptableValueRange<float>(0.2f, 2f)));
        FrameMaterial = cfg.Bind(V, "FrameMaterial", FrameMaterialMode.Meshy,
            "What the watch case and the cog are painted with: Meshy (their own painted texture in the game's lit Sawblade shader, " +
            "with a glow map like the Sawblade's) or Sawblade (the Sawblade's own painted gold).");
        FieldStyle = cfg.Bind(V, "FieldStyle", FieldStyleMode.DiceSwirl,
            "The magic inside the watch face and the cog's hole: DiceSwirl (a glowing painted face like the Dice's pips, with the " +
            "Sawblade's swirl scrolling over it), Dice (the face alone) or Swirl (the Sawblade's energy core alone).");
        Sounds = cfg.Bind(S, "Sounds", true, "Game sounds for Borrowed Time: pin, bolt hit, watch ticks, burst.");
        SoundPin = cfg.Bind(S, "PinSound", "timertick", "FMOD event when a watch appears (words that must all be in the event path, or a full event:/ path; logged).");
        SoundHit = cfg.Bind(S, "HitSound", "buzzsaw impact", "FMOD event when a bolt hits (e.g. 'buzzsaw impact' or 'timertick').");
        SoundTick = cfg.Bind(S, "TickSound", "timertick", "FMOD event for a watch's ticking (faster once the burst will kill).");
        SoundBurst = cfg.Bind(S, "BurstSound", "bell detonate", "FMOD event for the burst (the 'ding').");
        ClockHeight = cfg.Bind(V, "ClockHeight", 0.6f,
            new ConfigDescription("Not used since 0.7.18 (see WatchGap): the old gap above the enemy's hit collider.", new AcceptableValueRange<float>(-2f, 5f)));
        WatchGap = cfg.Bind(V, "WatchGap", 0.3f,
            new ConfigDescription("Gap between the BOTTOM of the pocket watch and the top of the enemy's visible model, in metres (it follows the model, " +
                                  "so it stays over tall enemies and over enemies Air lifts).", new AcceptableValueRange<float>(-1f, 3f)));
        Intensity = cfg.Bind(V, "Intensity", 1f,
            new ConfigDescription("How strongly the clocks and bursts are drawn (0 = invisible).", new AcceptableValueRange<float>(0f, 2f)));

        // 0.7.20 (in-game review): the watch 1.4x and the cog 1.3x; configs still on the old defaults move along
        if (Math.Abs(WatchSize.Value - 0.55f) < 0.001f) WatchSize.Value = 0.77f;
        // 0.7.24 (Stefan: the watches came too often): 2.5 s -> 4 s between casts; a value he set himself stays
        if (Math.Abs(Cooldown.Value - 2.5f) < 0.001f) Cooldown.Value = 4f;
        if (Math.Abs(BoltSize.Value - 0.6f) < 0.001f) BoltSize.Value = 0.78f;
        if (Math.Abs(WatchGap.Value - 0.35f) < 0.001f) WatchGap.Value = 0.3f;
    }

    public static BorrowedTimeSettings Settings() => new()
    {
        Cooldown = Cooldown.Value,
        Bolts = Bolts.Value,
        BoltDamageFactor = BoltDamageFactor.Value,
        ClockDuration = ClockDuration.Value,
        BankShare = BankShare.Value,
        BankCapMultiplier = BankCapMultiplier.Value,
        SplashShare = SplashShare.Value,
        SplashRadius = SplashRadius.Value,
    };
}
