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
        Assert.Equal(new Rgb(0.2f, 0.8f, 0.3f), themed.Base);
        var earth = ElementLook.For(102, new Rgb(1f, 1f, 1f)); // white = no colour
        Assert.Equal(ElementLook.EarthFallback, earth.Base); // brown-gold at its own brightness, not peach
        var air = ElementLook.For(103);
        Assert.Equal("Air", ElementLook.For(104).Name);
        Assert.Null(ElementLook.Split(103));
        Assert.True(ElementLook.For(-7).IsGold); // out-of-range values never throw
        Assert.Equal(ElementLook.AirFallback, air.Base);
    }

    [Fact]
    public void CogSpinsLikeTheVanillaSawbladeWithAFainterSmear()
    {
        Assert.Equal(432f, WoundMath.CogSpin);
        Assert.InRange(WoundMath.SmearFade(432f), 0.12f, 0.13f);
        Assert.Equal(0.4f, WoundMath.SmearFade(2000f), 3);
        Assert.Equal(0.05f, WoundMath.SmearFade(0f), 3);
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

    [Fact]
    public void ComboKeepsBothHalves()
    {
        var fire = ElementLook.FromBase("Fire", new Rgb(1f, 0.45f, 0.05f));
        var ice = ElementLook.FromBase("Ice", new Rgb(0.49f, 0.84f, 1f));
        var cyan = ElementLook.FromOrb("FireIce", new Rgb(0.19f, 0.89f, 1f), null);
        var look = ElementLook.Combo("FireIce", cyan, fire, ice);
        Assert.Equal(cyan.Core1, look.Core1);      // the vanilla combo glow stays the field
        Assert.Equal(fire.Swirl1, look.Swirl1);    // the swirl is the half the glow doesn't show
        Assert.Equal("Fire", ElementLook.SwirlHalf(look, fire, ice));
        var orange = ElementLook.FromOrb("FireDouble", new Rgb(0.96f, 0.32f, 0f), null);
        Assert.Equal("Ice", ElementLook.SwirlHalf(ElementLook.Combo("x", orange, fire, ice), fire, ice));
    }
}
