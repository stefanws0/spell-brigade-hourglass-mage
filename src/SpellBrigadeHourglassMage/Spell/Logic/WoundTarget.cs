namespace SpellBrigadeHourglassMage.Spell;

/// <summary>
/// 0.9.23 (Stefan: cogs did nothing on the spider statue objectives): what a wound hits through. A statue
/// (PetrifiedEnemy) has an EnemyHealthContainer, a Hitbox and a SpellTarget but no Enemy component, so the hitbox
/// came only from the Enemy and the small hits and the pop were silently dropped. The hitbox is now the Enemy's, else
/// the one on the health container's object, its parents, then its children.
/// </summary>
public static class WoundTarget
{
    public static T? Pick<T>(T? fromEnemy, T? onObject, T? inParent, T? inChildren) where T : class =>
        fromEnemy ?? onObject ?? inParent ?? inChildren;
}
