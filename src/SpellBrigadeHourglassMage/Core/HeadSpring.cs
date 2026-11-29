namespace SpellBrigadeHourglassMage.Core;

using System;

/// <summary>
/// Runtime secondary motion for the heavy glass on Horatio's collar: a damped spring per axis whose rest point is
/// pushed by the body's acceleration. The top lags behind, so it leans against the acceleration: back when he starts
/// running, forward when he stops, outward in a turn; then it wobbles and settles. Angles in degrees, in the
/// character's own frame (forward = the way he faces, right = his right).
/// </summary>
public sealed class HeadSpring
{
    /// <summary>Spring constant (1/s²): higher = snappier, quicker wobble.</summary>
    public float Stiffness = 90f;

    /// <summary>Damping (1/s): 2·sqrt(Stiffness) is critical; lower wobbles longer.</summary>
    public float Damping = 9f;

    /// <summary>Degrees of lean per m/s² of acceleration.</summary>
    public float Gain = 0.35f;

    /// <summary>Hard limit, so the glass never tips out of the collar.</summary>
    public float MaxTilt = 10f;

    /// <summary>Top of the glass towards the front (+) or back (-).</summary>
    public float TiltForward { get; private set; }

    /// <summary>Top of the glass towards his right (+) or left (-).</summary>
    public float TiltRight { get; private set; }

    private float _vf, _vr;

    /// <param name="dt">frame time in seconds (0 or less: nothing happens)</param>
    /// <param name="accelForward">body acceleration along his facing, m/s²</param>
    /// <param name="accelRight">body acceleration to his right, m/s²</param>
    public void Step(float dt, float accelForward, float accelRight)
    {
        if (!(dt > 0f)) return;
        dt = Math.Min(dt, 0.1f); // a hitch must not fling the glass
        float tf = Clamp(-Gain * accelForward), tr = Clamp(-Gain * accelRight);
        int steps = (int)Math.Ceiling(dt / (1f / 240f));
        float h = dt / steps;
        float f = TiltForward, r = TiltRight;
        for (int i = 0; i < steps; i++)
        {
            // semi-implicit Euler: stable for these stiffness values at 240 Hz
            _vf += (-Stiffness * (f - tf) - Damping * _vf) * h;
            _vr += (-Stiffness * (r - tr) - Damping * _vr) * h;
            f += _vf * h;
            r += _vr * h;
            if (Math.Abs(f) > MaxTilt) { f = Math.Sign(f) * MaxTilt; _vf = 0f; }
            if (Math.Abs(r) > MaxTilt) { r = Math.Sign(r) * MaxTilt; _vr = 0f; }
        }

        TiltForward = f;
        TiltRight = r;
    }

    public void Reset()
    {
        TiltForward = TiltRight = _vf = _vr = 0f;
    }

    private float Clamp(float x) => Math.Clamp(x, -MaxTilt, MaxTilt);
}
