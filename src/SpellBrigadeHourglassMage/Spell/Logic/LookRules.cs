namespace SpellBrigadeHourglassMage.Spell;

/// <summary>
/// 0.9.28 (Stefan: Reginald's orbs among Borrowed Time's cogs with the Split red): what a projectile's look should be
/// when the game sets it up (main bolt, split child, burst, or a pooled one reused). Pure, tested.
/// </summary>
public static class LookRules
{
    public enum Action
    {
        Leave,    // not ours and never was: the game's own look, nothing to do
        MakeCog,  // a Horatio's host-spell projectile: the cog look
        Restore,  // a pooled projectile that had the cog look, now someone else's: its own look back
    }

    public static Action Decide(bool hostSpell, bool ownerIsHoratio, bool hadCogLook) =>
        hostSpell && ownerIsHoratio ? Action.MakeCog : hadCogLook ? Action.Restore : Action.Leave;
}

/// <summary>
/// 0.9.28 (Stefan: the whole screen jittered with Split x3 + Explosion): the pops' screen shake, at most once per
/// <see cref="MinGap"/> seconds however many cogs pop. Pure, tested.
/// </summary>
public sealed class ShakeGate
{
    public float MinGap { get; }
    private float _last = float.NegativeInfinity;
    public int Allowed { get; private set; }
    public int Skipped { get; private set; }

    public ShakeGate(float minGap) => MinGap = minGap;

    public bool TryShake(float now)
    {
        if (now - _last < MinGap)
        {
            Skipped++;
            return false;
        }

        _last = now;
        Allowed++;
        return true;
    }
}

/// <summary>
/// 0.9.28 (Stefan: "a quick flash of a huge cogwheel covering the screen"): the bolt cog's local scale under a projectile
/// whose own scale changes (the game shrinks a dying bolt towards 0 and sets a reused one back in Setup). The cog keeps
/// its world size by dividing by the projectile's scale; near 0 that blew up (x10000), and a pooled bolt set back to full
/// size showed that blown-up cog for a frame. Pure, tested.
/// </summary>
public static class GearScale
{
    /// <summary>Below this projectile scale the cog is hidden (a dying or not yet placed bolt).</summary>
    public const float MinLossy = 0.05f;

    /// <summary>The local scale for a cog of world scale <paramref name="world"/> under a projectile of world scale <paramref name="lossy"/>; null = hide it.</summary>
    public static float? Local(float world, float lossy)
    {
        if (float.IsNaN(lossy) || lossy < MinLossy) return null;
        return world / lossy;
    }

    /// <summary>The guard: a cog's world size (m) or distance to the camera (m) that can't be right.</summary>
    public static bool Suspicious(float worldSize, float cameraDistance, float maxSize = 6f, float minDistance = 3f) =>
        float.IsNaN(worldSize) || worldSize > maxSize || cameraDistance < minDistance;
}

/// <summary>0.9.29: a bounded set of recent ids (the split bolts' spell ids); the oldest go first. Pure, tested.</summary>
public sealed class RecentIds
{
    private readonly System.Collections.Generic.HashSet<string> _set = new();
    private readonly System.Collections.Generic.Queue<string> _order = new();
    private readonly int _cap;

    public RecentIds(int cap) => _cap = System.Math.Max(1, cap);

    public int Count => _set.Count;

    public void Remember(string id)
    {
        if (!_set.Add(id)) return;
        _order.Enqueue(id);
        while (_order.Count > _cap) _set.Remove(_order.Dequeue());
    }

    public bool Contains(string id) => _set.Contains(id);
}

/// <summary>
/// 0.9.29 option (Stefan: Split redesign, "Homing splits"): the angle (degrees, about the up axis, from the parent
/// bolt's forward) a Split child flies at: towards the free target nearest to its own vanilla direction (the game's
/// +-45 degrees), within <paramref name="maxTurn"/> of it; null = keep the vanilla angle. Pure, tested.
/// </summary>
public static class SplitHoming
{
    public static float? Angle(float fwdX, float fwdZ, float fromX, float fromZ, float vanillaAngle,
        System.Collections.Generic.IEnumerable<(float X, float Z)> targets, float maxTurn = 90f)
    {
        float baseYaw = Yaw(fwdX, fwdZ);
        float? best = null;
        float bestOff = float.MaxValue;
        foreach (var (x, z) in targets)
        {
            float dx = x - fromX, dz = z - fromZ;
            if (dx * dx + dz * dz < 0.01f) continue;
            float rel = Wrap(Yaw(dx, dz) - baseYaw);
            float off = System.Math.Abs(Wrap(rel - vanillaAngle));
            if (off > maxTurn || off >= bestOff) continue;
            bestOff = off;
            best = rel;
        }

        return best;
    }

    /// <summary>Unity's yaw of a direction on the ground plane (0 = +Z, 90 = +X).</summary>
    public static float Yaw(float x, float z) => (float)(System.Math.Atan2(x, z) * 180.0 / System.Math.PI);

    public static float Wrap(float a)
    {
        a %= 360f;
        if (a > 180f) a -= 360f;
        if (a < -180f) a += 360f;
        return a;
    }
}
