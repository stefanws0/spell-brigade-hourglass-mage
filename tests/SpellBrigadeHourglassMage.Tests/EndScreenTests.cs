namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

/// <summary>0.9.23: the end-of-run stats show Borrowed Time for a Horatio, Astral Orbs for everyone else.</summary>
public class EndScreenTests
{
    [Fact]
    public void HoratioRowsByCharacterOrByTheLocalLastRun()
    {
        Assert.True(EndScreen.IsHoratioRow(1000, 1000, 5, 0, false));
        Assert.True(EndScreen.IsHoratioRow(15, 1000, 0, 0, true)); // the save's stand-in, this machine played Horatio
        Assert.False(EndScreen.IsHoratioRow(15, 1000, 3, 0, true)); // another player's stand-in
        Assert.False(EndScreen.IsHoratioRow(0, 1000, 0, 0, false)); // Reginald's Orb stays Astral Orbs
    }

    [Fact]
    public void OnlyTheHostTitleIsRenamed()
    {
        Assert.True(EndScreen.ShouldRename("Astral Orbs", "Astral Orbs", "Borrowed Time"));
        Assert.True(EndScreen.ShouldRename(" astral orbs ", "Astral Orbs", "Borrowed Time"));
        Assert.False(EndScreen.ShouldRename("1,100,000", "Astral Orbs", "Borrowed Time"));
        Assert.False(EndScreen.ShouldRename("Borrowed Time", "Borrowed Time", "Borrowed Time"));
        Assert.False(EndScreen.ShouldRename("Astral Orbs", null, "Borrowed Time"));
        Assert.False(EndScreen.ShouldRename("", "Astral Orbs", "Borrowed Time"));
    }
}
