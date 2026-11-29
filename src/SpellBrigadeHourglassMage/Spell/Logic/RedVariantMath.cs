namespace SpellBrigadeHourglassMage.Spell;

using System;

/// <summary>
/// Borrowed Time's own red (spell-variant) upgrades, spec step 3, as plain rules. Their ids are SpellVariant values the
/// game doesn't use (it stops at 40), so the game's own variant machinery (offers, picks, stacks, network sync) can
/// carry them.
/// </summary>
public static class RedVariantMath
{
    public const int Inheritance = 201;
    public const int ChainReaction = 202;
    public const int Insurance = 203;

    /// <summary>The vanilla variant reused as "Golden Volley" (PlayerSpell.BurstAmount): SpellVariant.Burst.</summary>
    public const int GoldenVolley = 0;

    public const float InheritRange = 4f;
    public const float ChainShare = 0.5f;
    public const float ChainRange = 6f;
    public const int ChainMaxStacks = 5;
    public const float InsuranceSpeed = 0.2f;
    public const float InsuranceReach = 1.3f;

    public static string Name(int variant) => variant switch
    {
        Inheritance => "Inheritance",
        ChainReaction => "Chain Reaction +1",
        Insurance => "Insurance",
        GoldenVolley => "Golden Volley",
        _ => "?",
    };

    public static string Description(int variant) => variant switch
    {
        Inheritance => "When a clocked enemy dies, its clock (time left and bank) jumps to the nearest unclocked enemy within 4 m.",
        ChainReaction => "When a bolt's clock bursts, it plants a smaller clock (50% bank) on 1 more nearby enemy per stack. Planted clocks don't chain again.",
        Insurance => "Your bolts also pin a clock on teammates they pass: damage they take is banked and healed back at 12.",
        _ => "",
    };

    public static int MaxStacks(int variant) => variant == ChainReaction ? ChainMaxStacks : 1;

    /// <summary>How many enemies a burst chains to for <paramref name="stacks"/> Chain Reaction stacks.</summary>
    public static int ChainTargets(int stacks) => Math.Max(0, Math.Min(ChainMaxStacks, stacks));

    /// <summary>A frozen clock's new due time when Last Grain ends: now plus the ripple stagger by its distance.</summary>
    public static float RippleDue(float now, float distance, float radius) => now + WatchMath.Stagger(distance, radius);
}
