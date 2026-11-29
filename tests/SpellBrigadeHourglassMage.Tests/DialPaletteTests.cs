namespace SpellBrigadeHourglassMage.Tests;

using System;
using System.Linq;
using SpellBrigadeHourglassMage.Core;
using Xunit;

public class DialPaletteTests
{
    [Fact]
    public void EveryLookExistsAndSunlitGoldIsTheDefault()
    {
        foreach (DialPaletteName n in Enum.GetValues(typeof(DialPaletteName)))
            Assert.Equal(n, DialPalette.Get(n).Name);
        Assert.Equal(DialPaletteName.SunlitGold, default(DialPaletteName));
    }

    /// <summary>The chosen looks match the game's ground spells: no HDR glow strong enough to blow out with bloom.</summary>
    [Fact]
    public void NewLooksKeepTheirGlowLow()
    {
        foreach (var p in DialPalette.All.Values.Where(p => p.Name != DialPaletteName.Classic))
            foreach (var g in new[] { p.FaceGlow, p.RimGlow, p.MarkGlow, p.NumGlow, p.HandGlow, p.SmearGlow })
                Assert.True(Math.Max(g.R, Math.Max(g.G, g.B)) <= 0.45f, $"{p.Name} glow {g}");
    }

    [Fact]
    public void SunlitGoldIsWarm()
    {
        var p = DialPalette.Get(DialPaletteName.SunlitGold);
        Assert.True(p.FaceTint.R > p.FaceTint.B && p.RimTint.R > p.RimTint.B && p.HandTint.R > p.HandTint.B);
        Assert.True(p.Face > 0.3f && p.Rim > 0.5f);
    }
}
