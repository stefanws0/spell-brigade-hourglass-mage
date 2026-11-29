namespace SpellBrigadeHourglassMage.Tests;

using System.IO;
using SpellBrigadeHourglassMage.Core;
using Xunit;

public class IdsAndSaveTests
{
    [Fact]
    public void PrefabHashIsStable()
    {
        Assert.Equal(Ids.Fnv1a(Ids.HashSeed), Ids.PrefabHash);
        Assert.NotEqual(0u, Ids.PrefabHash);
        // the two gameplay prefabs from the research (IllusionMage, PotatoMage)
        Assert.NotEqual(952008228u, Ids.PrefabHash);
        Assert.NotEqual(963624440u, Ids.PrefabHash);
    }

    [Fact]
    public void FnvKnownValue() => Assert.Equal(0xe40c292cu, Ids.Fnv1a("a"));

    [Fact]
    public void PicksAnotherHashOnCollision()
    {
        var h = Ids.PickFreeHash(new[] { Ids.PrefabHash });
        Assert.NotEqual(Ids.PrefabHash, h);
        Assert.Equal(h, Ids.PickFreeHash(new[] { Ids.PrefabHash })); // same on every peer
        Assert.Equal(Ids.PrefabHash, Ids.PickFreeHash(new uint[0]));
    }

    [Fact]
    public void VanillaSelection()
    {
        Assert.Equal(15, ModSave.VanillaSelection(1000, 15));
        Assert.Equal(3, ModSave.VanillaSelection(3, 15));
        Assert.Equal(15, ModSave.VanillaSelection(1000, 500));
    }

    [Fact]
    public void RoundTrips()
    {
        var path = Path.Combine(Path.GetTempPath(), "hgm-test-" + System.Guid.NewGuid() + ".json");
        try
        {
            var s = new ModSave { Selected = true, Rank = 4, RankProgress = 0.5f, Prestige = 1, HasRank = true };
            s.Save(path);
            s.Rank = 5;
            s.Save(path); // replaces the existing file
            var r = ModSave.Load(path);
            Assert.True(r.Selected);
            Assert.Equal(5, r.Rank);
            Assert.Equal(0.5f, r.RankProgress);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void BrokenJsonGivesDefaults() => Assert.False(ModSave.FromJson("{not json").Selected);
}
