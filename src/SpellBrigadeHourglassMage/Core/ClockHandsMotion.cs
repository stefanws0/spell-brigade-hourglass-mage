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
    private bool _show;
    private float _showMinute, _showHour;      // total forward travel of each hand in the show

    /// <summary>The select-screen show (0.8.5): wait <see cref="ShowDelay"/>, spin forward ~3.5 turns speeding up,
    /// snap back <see cref="ShowSnapBack"/> degrees onto 12 with an overshoot, hold, then tick on from 12:00.</summary>
    public const float ShowDelay = 0.15f, ShowSpinTime = 1.0f, ShowSnapTime = 0.3f, ShowSnapBack = 60f;
    public const int ShowTurns = 3;

    public enum Phase
    {
        Ticking,
        Rewinding,
        Frozen,
        Showing,
    }

    public Phase State { get; private set; } = Phase.Ticking;
    public float Minute { get; private set; } = StartMinute;
    public float Hour { get; private set; } = StartHour;

    /// <summary>Last Grain: spin back, then hold still until <paramref name="holdSeconds"/> after now (at least the rewind).</summary>
    public void Rewind(float holdSeconds)
    {
        _show = false;
        _fromMinute = Minute;
        _fromHour = Hour;
        _t = 0f;
        _hold = Math.Max(holdSeconds, RewindTime);
        State = Phase.Rewinding;
    }

    /// <summary>Select on the menu: the clock-hand show, then normal ticking from 12:00 once <paramref name="holdSeconds"/> have passed.</summary>
    public void Show(float holdSeconds)
    {
        _fromMinute = Minute;
        _fromHour = Hour;
        // travel so both hands come out of the spin ShowSnapBack degrees past 12, whatever they started at
        _showMinute = 360f * ShowTurns + Wrap(ShowSnapBack - _fromMinute);
        _showHour = 360f * ShowTurns + Wrap(ShowSnapBack - _fromHour);
        _t = 0f;
        _hold = Math.Max(holdSeconds, ShowDelay + ShowSpinTime + ShowSnapTime);
        _show = true;
        State = Phase.Showing;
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
        if (_show)
        {
            UpdateShow();
            return;
        }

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

    private void UpdateShow()
    {
        if (_t < ShowDelay)
        {
            Minute = _fromMinute;
            Hour = _fromHour;
        }
        else if (_t < ShowDelay + ShowSpinTime)
        {
            float u = (_t - ShowDelay) / ShowSpinTime;
            float e = u * u;                                  // ease in: the spin speeds up to the snap
            Minute = Wrap(_fromMinute + _showMinute * e);
            Hour = Wrap(_fromHour + _showHour * e);
        }
        else if (_t < ShowDelay + ShowSpinTime + ShowSnapTime)
        {
            float u = (_t - ShowDelay - ShowSpinTime) / ShowSnapTime;
            float back = ShowSnapBack * EaseOutBack(u);       // overshoots past 12, settles on it
            Minute = Wrap(ShowSnapBack - back);
            Hour = Wrap(ShowSnapBack - back);
        }
        else
        {
            Minute = 0f;
            Hour = 0f;
        }

        State = _t < ShowDelay + ShowSpinTime + ShowSnapTime ? Phase.Showing : Phase.Frozen;
        if (_t >= _hold)
        {
            _show = false;
            State = Phase.Ticking;
            _m0 = 0f;
            _h0 = 0f;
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
