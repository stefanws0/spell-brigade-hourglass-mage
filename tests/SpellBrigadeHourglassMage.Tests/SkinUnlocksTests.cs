namespace SpellBrigadeHourglassMage.Tests;

using System.Linq;
using SpellBrigadeHourglassMage.Core;
using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class SkinUnlocksTests
{
    private const int Sandglass = 1000, Watch = 1001, Candle = 1002, Cuckoo = 1003;

    [Theory]
    [InlineData(1, 0, false, false, false)]
    [InlineData(2, 0, false, false, false)]
    [InlineData(3, 0, true, false, false)]
    [InlineData(5, 0, true, false, false)]
    [InlineData(6, 0, true, true, false)]
    [InlineData(10, 0, true, true, false)]
    [InlineData(1, 1, true, true, true)]   // after prestige the rank starts again; the rank skins stay open
    [InlineData(4, 3, true, true, true)]
    public void UnlocksFollowRankAndPrestige(int rank, int prestige, bool watch, bool candle, bool cuckoo)
    {
        Assert.True(SkinUnlocks.IsUnlocked(Sandglass, rank, prestige));
        Assert.Equal(watch, SkinUnlocks.IsUnlocked(Watch, rank, prestige));
        Assert.Equal(candle, SkinUnlocks.IsUnlocked(Candle, rank, prestige));
        Assert.Equal(cuckoo, SkinUnlocks.IsUnlocked(Cuckoo, rank, prestige));
    }

    [Fact]
    public void DebugSwitchOpensEverySkin()
    {
        foreach (var s in Skins.All) Assert.True(SkinUnlocks.IsUnlocked(s.SkinId, 1, 0, unlockAll: true));
    }

    [Fact]
    public void OtherSkinsAreNeverLocked()
    {
        Assert.True(SkinUnlocks.IsUnlocked(0, 1, 0));
        Assert.True(SkinUnlocks.IsUnlocked(1004, 1, 0));
    }

    [Fact]
    public void LockTexts()
    {
        Assert.Equal("Reach rank 3 as Horatio", SkinUnlocks.LockText(Watch));
        Assert.Equal("Reach rank 6 as Horatio", SkinUnlocks.LockText(Candle));
        Assert.Equal("Reach Prestige 1 as Horatio", SkinUnlocks.LockText(Cuckoo));
        Assert.Equal("", SkinUnlocks.LockText(Sandglass));
    }

    [Fact]
    public void LockTextsAreLocalizedUnderDistinctKeys()
    {
        var e = Texts.Entries(new LastGrainSettings());
        foreach (var id in new[] { Watch, Candle, Cuckoo })
            Assert.Equal(SkinUnlocks.LockText(id), e.Single(x => x.Key == SkinUnlocks.LockKey(id)).Text);
        Assert.Equal(e.Count, e.Select(x => x.Key).Distinct().Count());
    }

    [Fact]
    public void LockedSavedSkinFallsBackToSandglass()
    {
        bool On(int _) => true;
        Assert.Equal(Sandglass, SkinUnlocks.Wearable(Candle, On, id => SkinUnlocks.IsUnlocked(id, 3, 0)));
        Assert.Equal(Watch, SkinUnlocks.Wearable(Watch, On, id => SkinUnlocks.IsUnlocked(id, 3, 0)));
        Assert.Equal(Sandglass, SkinUnlocks.Wearable(Cuckoo, On, id => SkinUnlocks.IsUnlocked(id, 9, 0)));
        Assert.Equal(Cuckoo, SkinUnlocks.Wearable(Cuckoo, On, id => SkinUnlocks.IsUnlocked(id, 1, 1)));
        Assert.Equal(Sandglass, SkinUnlocks.Wearable(Cuckoo, id => id != Cuckoo, _ => true)); // switched off
        Assert.Equal(Sandglass, SkinUnlocks.Wearable(15, On, On)); // not one of his
    }

    [Fact]
    public void SelectionGetterFallsBackWhileLocked()
    {
        bool Rank1(int id) => SkinUnlocks.IsUnlocked(id, 1, 0);
        Assert.Equal(Sandglass, SelectionFix.Skin(1000, 0, Watch, Rank1));
        Assert.False(SelectionFix.SkinAvailable(Cuckoo, true, true, Rank1));
        Assert.True(SelectionFix.SkinAvailable(Sandglass, false, true, Rank1));
    }

    [Fact]
    public void OnlyTheCuckooIsThePrestigeSkinAndItHasNoBorrowedTime()
    {
        Assert.Equal(26, SkinUnlocks.PrestigeSpell); // SpellType.Fist
        foreach (var s in Skins.All)
        {
            Assert.Equal(s.SkinId == Cuckoo, SkinUnlocks.IsPrestigeSkin(s.SkinId));
            Assert.Equal(s.SkinId != Cuckoo, SkinUnlocks.HoldsBorrowedTime(s.SkinId));
        }
    }

    [Fact]
    public void CuckooRowOnTheEndScreenIsPlain()
    {
        Assert.True(EndScreen.IsHoratioRow(1000, 1000, 5, 0, false, Watch));
        Assert.False(EndScreen.IsHoratioRow(1000, 1000, 5, 0, false, Cuckoo));
    }
}

public class SkinRankGuardTests
{
    [Fact]
    public void RecoveredRunNeverSetsHoratiosRank()
    {
        Assert.False(SkinUnlocks.RankMaySet(1000, recoveringRun: true));
        Assert.True(SkinUnlocks.RankMaySet(1000, recoveringRun: false)); // the end of a run raises his rank as usual
        Assert.True(SkinUnlocks.RankMaySet(16, recoveringRun: true));    // the game's own wizards keep their recovery
    }

    [Fact]
    public void SummaryNamesRankPrestigeAndLocks()
    {
        Assert.Equal("rank 1, prestige 0: open 1000; locked 1001, 1002, 1003", SkinUnlocks.Summary(1, 0, false));
        Assert.Equal("rank 3, prestige 0: open 1000, 1001; locked 1002, 1003", SkinUnlocks.Summary(3, 0, false));
        Assert.Equal("rank 1, prestige 1: open 1000, 1001, 1002, 1003; locked none", SkinUnlocks.Summary(1, 1, false));
        Assert.Contains("all unlocked for testing", SkinUnlocks.Summary(1, 0, true));
    }
}
