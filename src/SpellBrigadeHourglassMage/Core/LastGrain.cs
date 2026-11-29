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

    public float Duration = 4f;
    public float Cooldown = 45f;
    public float Radius = 6f;

    /// <summary>Slow strength passed to the game's slow-down stacks: 0.6 = enemies at 40 % speed.</summary>
    public float SlowFactor = 0.6f;

    public float SpeedMultiplier => Math.Clamp(1f - SlowFactor, 0.01f, 1f);
}

/// <summary>
/// One Hourglass Mage's perk state, the same shape as the game's ClientFrenzyState: Available → (health drops below
/// the threshold) → Active for Duration → Cooldown for Cooldown → Available. Fed with the player's replicated health on
/// every peer, so every peer reaches the same state without any network message.
/// </summary>
public sealed class LastGrainState
{
    private readonly LastGrainSettings _s;

    public LastGrainState(LastGrainSettings settings) => _s = settings;

    public GrainState State { get; private set; } = GrainState.Available;

    /// <summary>Time the current state started (same clock as the <c>now</c> arguments).</summary>
    public float StateStart { get; private set; }

    public event Action<GrainState>? Changed;

    public static bool IsBelowThreshold(float current, float max, float threshold) =>
        max > 0f && current > 0f && current / max < threshold;

    /// <summary>Call every frame with the player's health. Returns true if the state changed.</summary>
    public bool Update(float currentHealth, float maxHealth, float now)
    {
        switch (State)
        {
            case GrainState.Available:
                if (IsBelowThreshold(currentHealth, maxHealth, _s.HpThreshold)) return Set(GrainState.Active, now);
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

    private bool Set(GrainState s, float now)
    {
        bool changed = State != s;
        State = s;
        StateStart = now;
        if (changed) Changed?.Invoke(s);
        return changed;
    }
}
