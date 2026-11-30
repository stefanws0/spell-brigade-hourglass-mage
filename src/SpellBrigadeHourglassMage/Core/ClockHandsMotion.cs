namespace SpellBrigadeHourglassMage.Core;

using System;

/// <summary>
/// The two hands on a clock-faced skin (the Pocket Watch), in degrees clockwise from 12 o'clock as seen from the front.
/// Normally the minute hand ticks one step (6°) every second with a small overshoot, and the hour hand creeps along
/// at a twelfth of that. When Last Grain fires (<see cref="Rewind"/>) both hands spin backwards fast (two full turns in
/// 0.6 s), stand still while the slow lasts, then tick on from where they stopped.
/// tools/blender/skin_pocket_watch/pw_review.py has a Python copy of this for the review renders.
/// </summary>
public sealed class ClockHandsMotion
{
    public const float Step = 6f;            // minute hand, degrees per tick
    public const float HourStep = Step / 12f;
    public const float TickEase = 0.18f;      // seconds a tick takes to land
    public const float RewindTime = 0.6f;
    public const int RewindTurns = 2;
    public const float StartMinute = 60f;     // 10:10, the clockmaker's smile
    public const float StartHour = 305f;
    private const float Overshoot = 1.70158f * 0.6f;

    private float _m0 = StartMinute, _h0 = StartHour;
    private int _ticks;
    private float _age, _t, _hold, _fromMinute, _fromHour;

    public enum Phase
    {
        Ticking,
        Rewinding,
        Frozen,
    }

    public Phase State { get; private set; } = Phase.Ticking;
    public float Minute { get; private set; } = StartMinute;
    public float Hour { get; private set; } = StartHour;

    /// <summary>Last Grain: spin back, then hold still until <paramref name="holdSeconds"/> after now (at least the rewind).</summary>
    public void Rewind(float holdSeconds)
    {
        _fromMinute = Minute;
        _fromHour = Hour;
        _t = 0f;
        _hold = Math.Max(holdSeconds, RewindTime);
        State = Phase.Rewinding;
    }

    public void Update(float dt)
    {
        if (!(dt > 0f)) dt = 0f;
        if (State == Phase.Ticking)
        {
            _age += dt;
            while (_age >= 1f)
            {
                _age -= 1f;
                _ticks++;
            }

            float k = _ticks > 0 ? _ticks - 1 + EaseOutBack(Math.Min(1f, _age / TickEase)) : 0f;
            Minute = Wrap(_m0 + Step * k);
            Hour = Wrap(_h0 + HourStep * k);
            return;
        }

        _t += dt;
        if (_t < RewindTime)
        {
            State = Phase.Rewinding;
            float back = 360f * RewindTurns * EaseInOut(_t / RewindTime);
            Minute = Wrap(_fromMinute - back);
            Hour = Wrap(_fromHour - back);
            return;
        }

        Minute = _fromMinute;
        Hour = _fromHour;
        State = Phase.Frozen;
        if (_t >= _hold)
        {
            State = Phase.Ticking;
            _m0 = _fromMinute;
            _h0 = _fromHour;
            _ticks = 0;
            _age = 0f;
        }
    }

    public static float EaseOutBack(float x)
    {
        float c3 = Overshoot + 1f, u = x - 1f;
        return 1f + c3 * u * u * u + Overshoot * u * u;
    }

    public static float EaseInOut(float x) =>
        x < 0.5f ? 4f * x * x * x : 1f - MathF.Pow(-2f * x + 2f, 3f) / 2f;

    public static float Wrap(float deg)
    {
        deg %= 360f;
        return deg < 0f ? deg + 360f : deg;
    }
}
