namespace SpellBrigadeHourglassMage.Core;

using System;

/// <summary>
/// Ground-plane velocity and acceleration of the character from its position each frame, smoothed (physics steps and
/// network updates arrive unevenly). Only the acceleration drives the glass's lean: at a constant running speed it
/// goes to zero, so the glass returns upright. A jump in position (teleport, respawn) resets everything.
/// </summary>
public sealed class MotionTracker
{
    public const float VelocitySmoothing = 0.04f; // seconds
    public const float AccelSmoothing = 0.05f;
    public const float TeleportSpeed = 20f;       // m/s; faster than any run

    private bool _has;
    private float _px, _pz, _vx, _vz;

    public float AccelX { get; private set; }
    public float AccelZ { get; private set; }

    /// <returns>false when this sample only (re)started the tracker</returns>
    public bool Update(float x, float z, float dt)
    {
        if (!(dt > 0f)) return _has;
        if (!_has)
        {
            Reset(x, z);
            return false;
        }

        float rvx = (x - _px) / dt, rvz = (z - _pz) / dt;
        _px = x;
        _pz = z;
        if (rvx * rvx + rvz * rvz > TeleportSpeed * TeleportSpeed)
        {
            Reset(x, z);
            return false;
        }

        float k = 1f - MathF.Exp(-dt / VelocitySmoothing);
        float nvx = _vx + (rvx - _vx) * k, nvz = _vz + (rvz - _vz) * k;
        float ax = (nvx - _vx) / dt, az = (nvz - _vz) / dt;
        _vx = nvx;
        _vz = nvz;
        float ka = 1f - MathF.Exp(-dt / AccelSmoothing);
        AccelX += (ax - AccelX) * ka;
        AccelZ += (az - AccelZ) * ka;
        return true;
    }

    public void Reset(float x, float z)
    {
        _has = true;
        _px = x;
        _pz = z;
        _vx = _vz = AccelX = AccelZ = 0f;
    }

    public void Clear() => _has = false;
}
