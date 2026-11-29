namespace SpellBrigadeHourglassMage.Core;

using System;

public enum GrainState
{
    Available = 0,
    Active = 1,
    Cooldown = 2,
}

/// <summary>Tunables of the "Last Grain" perk (from the config).</summary>
public sealed class LastGrainSettings
{
    /// <summary>Health fraction (0..1) below which the bubble opens.</summary>
    public float HpThreshold = 0.30f;

    /// <summary>Seconds the bubble stays open. 6 since 0.7.5 (Stefan: 50 % longer; it was 4).</summary>
    public float Duration = 6f;
    public float Cooldown = 45f;
    /// <summary>Metres. 7.8 since 0.7.2 (Stefan: 30 % bigger; it was 6).</summary>
    public float Radius = 7.8f;

    /// <summary>The default before 0.7.2: configs still holding it are moved to the new default.</summary>
    public const float OldDefaultRadius = 6f;

    /// <summary>The default before 0.7.5: configs still holding it are moved to the new default.</summary>
    public const float OldDefaultDuration = 4f;

    /// <summary>Slow strength passed to the game's slow-down stacks: 0.7 = enemies at 30 % speed.</summary>
    public float SlowFactor = 0.7f;

    public float SpeedMultiplier => Math.Clamp(1f - SlowFactor, 0.01f, 1f);

    /// <summary>
    /// The speed an enemy ends up at, by the game's own rule (NetworkBehaviourWithSlowDown.UpdateSpeedMultiplier):
    /// slowdown = clamp((1 - resistance) * strongest slow, 0, 0.99), speed = 1 - slowdown.
    /// </summary>
    public static float EnemySpeed(float slowFactor, float resistance) =>
        1f - Math.Clamp((1f - resistance) * slowFactor, 0f, 0.99f);
}

/// <summary>
/// One Hourglass Mage's perk state, the same shape as the game's ClientFrenzyState: Available → (a hit leaves health
/// below the threshold) → Active for Duration → Cooldown for Cooldown → Available. Only a hit (health going down)
/// opens the bubble: coming off cooldown while still low does not. Fed with the player's replicated health on every
/// peer, so every peer reaches the same state without any network message.
/// </summary>
public sealed class LastGrainState
{
    private readonly LastGrainSettings _s;

    public LastGrainState(LastGrainSettings settings) => _s = settings;

    public GrainState State { get; private set; } = GrainState.Available;

    /// <summary>Time the current state started (same clock as the <c>now</c> arguments).</summary>
    public float StateStart { get; private set; }

    public event Action<GrainState>? Changed;

    private float _lastHealth = float.NaN;

    public static bool IsBelowThreshold(float current, float max, float threshold) =>
        max > 0f && current > 0f && current / max < threshold;

    /// <summary>True when health went down since the last update (a hit), ignoring float noise.</summary>
    public static bool WasHit(float last, float current) => !float.IsNaN(last) && current < last - 0.001f;

    /// <summary>Call every frame with the player's health. Returns true if the state changed.</summary>
    public bool Update(float currentHealth, float maxHealth, float now)
    {
        bool hit = WasHit(_lastHealth, currentHealth);
        _lastHealth = currentHealth;
        switch (State)
        {
            case GrainState.Available:
                if (hit && IsBelowThreshold(currentHealth, maxHealth, _s.HpThreshold)) return Set(GrainState.Active, now);
                break;
            case GrainState.Active:
                // a downed player (0 health) ends the bubble early
                if (now - StateStart >= _s.Duration || currentHealth <= 0f) return Set(GrainState.Cooldown, now);
                break;
            case GrainState.Cooldown:
                if (now - StateStart >= _s.Cooldown) return Set(GrainState.Available, now);
                break;
        }

        return false;
    }

    /// <summary>0..1 progress of the cooldown (1 = ready). Active counts as 0, Available as 1.</summary>
    public float CooldownFill(float now) => State switch
    {
        GrainState.Available => 1f,
        GrainState.Active => 0f,
        _ => _s.Cooldown <= 0f ? 1f : Math.Clamp((now - StateStart) / _s.Cooldown, 0f, 1f),
    };

    /// <summary>Seconds left in the Active state, 0 otherwise.</summary>
    public float ActiveRemaining(float now) => State == GrainState.Active ? Math.Max(0f, _s.Duration - (now - StateStart)) : 0f;

    public void Reset(float now) => Set(GrainState.Available, now);

    /// <summary>Debug: open the bubble now if it is ready.</summary>
    public bool ForceActivate(float now) => State == GrainState.Available && Set(GrainState.Active, now);

    /// <summary>
    /// Debug hotkey: open the bubble now whatever the cooldown or health (0.6.0 used <see cref="ForceActivate"/>,
    /// which did nothing while recharging, so Ctrl+G seemed dead for 45 s after every bubble). A bubble already open
    /// starts over.
    /// </summary>
    public bool DebugActivate(float now)
    {
        if (State == GrainState.Active) StateStart = now;
        return Set(GrainState.Active, now) || true;
    }

    private bool Set(GrainState s, float now)
    {
        bool changed = State != s;
        State = s;
        StateStart = now;
        if (changed) Changed?.Invoke(s);
        return changed;
    }
}
