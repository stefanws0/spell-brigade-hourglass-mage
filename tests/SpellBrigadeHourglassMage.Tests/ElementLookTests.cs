namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class ElementLookTests
{
    [Fact]
    public void NoElementIsGold()
    {
        Assert.True(ElementLook.For(ElementLook.None).IsGold);
        Assert.True(ElementLook.For(99).IsGold); // unknown, no theme colour, no name
    }

    [Theory]
    [InlineData(1, "Fire")]
    [InlineData(3, "Lightning")]
    [InlineData(6, "Acid")]
    [InlineData(10, "Ice")]
    [InlineData(15, "Dark")]
    [InlineData(2, "Fire")]   // doubles look like the single element
    [InlineData(16, "Dark")]
    public void SinglesAndDoublesUseTheVanillaTable(int element, string name) => Assert.Equal(name, ElementLook.For(element).Name);

    [Fact]
    public void VanillaSawbladeCoreColours()
    {
        Assert.Equal(new Rgb(2.3f, 1.08f, 0.08f), ElementLook.For(ElementLook.Fire).Core1);
        Assert.Equal(new Rgb(0.36f, 1.81f, 2.46f), ElementLook.For(ElementLook.Ice).Core1);
        Assert.Equal(new Rgb(0.88f, 0f, 2f), ElementLook.For(ElementLook.Dark).Core1);
    }

    [Fact]
    public void TwoElementsFieldFromTheFirstSwirlAndSparksFromTheSecond()
    {
        var fireIce = ElementLook.For(12);
        var fire = ElementLook.For(ElementLook.Fire);
        var ice = ElementLook.For(ElementLook.Ice);
        Assert.Equal(fire.Core1, fireIce.Core1);
        Assert.Equal(fire.Halo, fireIce.Halo);
        Assert.Equal(ice.Swirl1, fireIce.Swirl1);
        Assert.Equal(ice.Spark, fireIce.Spark);
        Assert.Equal((ElementLook.Acid, ElementLook.Dark), ElementLook.Split(19));
        Assert.Equal((ElementLook.Ice, ElementLook.Lightning), ElementLook.Split(14));
        for (int e = 1; e <= 20; e++) Assert.NotNull(ElementLook.Split(e));
    }

    [Fact]
    public void ModElementsUseTheThemeColourElseTheFallbacks()
    {
        var themed = ElementLook.For(101, new Rgb(0.2f, 0.8f, 0.3f));
        Assert.Equal("Earth", themed.Name);
        Assert.Equal(new Rgb(0.25f, 1f, 0.375f), themed.Base);
        var earth = ElementLook.For(102, new Rgb(1f, 1f, 1f)); // white = no colour
        Assert.Equal(ElementLook.EarthFallback.Normalized(), earth.Base);
        var air = ElementLook.For(103);
        Assert.Equal("Air", ElementLook.For(104).Name);
        Assert.Null(ElementLook.Split(103));
        Assert.True(ElementLook.For(-7).IsGold); // out-of-range values never throw
        Assert.Equal(ElementLook.AirFallback.Normalized(), air.Base);
    }

    [Fact]
    public void ElementBankWarnsWithBrightnessThenPulse()
    {
        Assert.Equal((1f, 0f), WatchMath.ElementBank(0f, 0f));
        Assert.Equal(1.4f, WatchMath.ElementBank(0.5f, 0f).Bright, 3);
        Assert.True(WatchMath.ElementBank(0.99f, 0f).White == 0f);
        var (b, w) = WatchMath.ElementBank(1f, 1f / 32f); // pulse peak at 8 Hz
        Assert.InRange(b, 1.89f, 1.91f);
        Assert.InRange(w, 0.59f, 0.61f);
    }

    [Fact]
    public void CogSpinsLikeTheVanillaSawbladeWithAFainterSmear()
    {
        Assert.Equal(432f, WatchMath.CogSpin);
        Assert.InRange(WatchMath.SmearFade(432f), 0.12f, 0.13f);
        Assert.Equal(0.4f, WatchMath.SmearFade(2000f), 3);
        Assert.Equal(0.05f, WatchMath.SmearFade(0f), 3);
    }

    [Fact]
    public void OrbColoursKeepTheirHue()
    {
        // the vanilla Orb's Dark and Acid glows (orb_dark_glow, orb_acid_glow)
        var dark = ElementLook.FromOrb("Dark", new Rgb(0.6f, 0.37f, 0.98f), new Rgb(0.24f, 0.16f, 0.34f));
        Assert.True(dark.Base.B > dark.Base.R && dark.Base.R > dark.Base.G); // violet, not magenta (R > B)
        var acid = ElementLook.FromOrb("Acid", new Rgb(0.46f, 0.59f, 0.04f), null);
        Assert.True(acid.Base.G > acid.Base.R && acid.Base.B < 0.1f); // green leads
    }
}
