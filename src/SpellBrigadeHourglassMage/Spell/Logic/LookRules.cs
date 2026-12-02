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
