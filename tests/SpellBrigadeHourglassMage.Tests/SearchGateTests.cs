using SpellBrigadeHourglassMage.Core;
using Xunit;

public class SearchGateTests
{
    [Fact]
    public void AMissIsRetriedTwiceThenNotAgainThisScene()
    {
        var g = new SearchGate();
        Assert.True(g.Allow("mesh|VfxSwirl", 1, 0f));     // at once
        Assert.False(g.Allow("mesh|VfxSwirl", 1, 5f));
        Assert.True(g.Allow("mesh|VfxSwirl", 1, 10f));    // +10 s
        Assert.False(g.Allow("mesh|VfxSwirl", 1, 30f));
        Assert.True(g.Allow("mesh|VfxSwirl", 1, 40f));    // +30 s
        for (float t = 41f; t < 2000f; t += 7f) Assert.False(g.Allow("mesh|VfxSwirl", 1, t)); // the rest of the run: none
    }

    [Fact]
    public void ANewSceneSearchesAgainAndKeysAreSeparate()
    {
        var g = new SearchGate();
        for (int i = 0; i < 3; i++) g.Allow("theme", 1, i * 100f);
        Assert.False(g.Allow("theme", 1, 500f));
        Assert.True(g.Allow("other", 1, 500f));
        Assert.True(g.Allow("theme", 2, 501f)); // the run's scene
    }
}
