namespace SpellBrigadeHourglassMage.Spell;

using System;

/// <summary>
/// 0.9.23 (Stefan: the overhead cogs are THE attack): every Borrowed Time hit puts a cog on an enemy or grows its cog
/// one size step (1 .. SizeMax; the red "+2 Max Size" adds 2 per pick). A bigger cog crits more on its ticks and pop
/// and its pop bursts wider. Pure, tested.
/// </summary>
public static class CogSize
{
    /// <summary>The largest size: <paramref name="sizeMax"/> + <paramref name="perPick"/> per pick (picks capped at <paramref name="maxPicks"/>).</summary>
    public static int Max(int sizeMax, int picks, int perPick, int maxPicks) =>
        Math.Max(1, sizeMax) + Math.Max(0, perPick) * Math.Max(0, Math.Min(picks, Math.Max(0, maxPicks)));

    public static int Grow(int size, int max) => Math.Min(Math.Max(1, max), Math.Max(1, size) + 1);

    /// <summary>Extra crit chance (0..1) of a cog of <paramref name="size"/>: <paramref name="perStep"/> per step above 1.</summary>
    /// <summary>
    /// 0.9.23 (balance: Borrowed Time fell to 0.6x Hatty at party level 16 while level with him at 10): its wound damage
    /// (ticks, pop, bounces) x (1 + <paramref name="perLevel"/> per party level above <paramref name="from"/>).
    /// </summary>
    public static float LevelScale(int level, int from, float perLevel, float max = 1.7f) =>
        Math.Min(Math.Max(1f, max), 1f + Math.Max(0f, perLevel) * Math.Max(0, level - from)); // capped (long runs reach level 60+)

    /// <summary>0.9.23: a cog's small-hit damage multiplier: 1 + <paramref name="perStep"/> per step above 1.</summary>
    public static float TickMultiplier(int size, float perStep) => 1f + Math.Max(0f, perStep) * Math.Max(0, size - 1);

    /// <summary>
    /// 0.9.23 (Explosion banks into cogs): how many ticks a blast of <paramref name="damage"/> adds to a cog worth
    /// <paramref name="tickDamage"/> a tick (at least 1, at most <paramref name="cap"/>).
    /// </summary>
    public static int BankedTicks(float damage, float tickDamage, int cap) =>
        tickDamage <= 0f ? 1 : Math.Max(1, Math.Min(Math.Max(1, cap), (int)Math.Round(damage / tickDamage)));

    public static float CritBonus(int size, float perStep) => Math.Max(0f, perStep) * Math.Max(0, size - 1);

    /// <summary>The pop burst's radius: <paramref name="radiusBase"/> + <paramref name="perStep"/> per step above 1.</summary>
    public static float Radius(int size, float radiusBase, float perStep) => Math.Max(0f, radiusBase) + Math.Max(0f, perStep) * Math.Max(0, size - 1);

    /// <summary>How grown the cog looks, 0..1 over sizes 1 .. <paramref name="visualMax"/>.</summary>
    public static float Fill(int size, int visualMax) => visualMax <= 1 ? 1f : Math.Max(0f, Math.Min(1f, (size - 1f) / (visualMax - 1f)));

    /// <summary>A crit chance in the game's scale (percent when above 1.5) plus a bonus fraction.</summary>
    public static float AddChance(float gameChance, float bonus) => gameChance > 1.5f ? gameChance + bonus * 100f : gameChance + bonus;
}
