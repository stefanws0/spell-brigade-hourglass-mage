namespace SpellBrigadeHourglassMage.Tests;

using System.Linq;
using SpellBrigadeHourglassMage.Core;
using Xunit;

public class BubbleTests
{
    [Theory]
    [InlineData(0f, 0f, true)]
    [InlineData(6f, 0f, true)]
    [InlineData(4.3f, 4.3f, false)]
    [InlineData(0f, -5.9f, true)]
    [InlineData(10f, 0f, false)]
    public void InsideIgnoresHeight(float x, float z, bool inside) => Assert.Equal(inside, BubbleMath.IsInside(0, 0, x, z, 6));

    [Fact]
    public void SlowedMovesOnlyPartOfTheStep() => Assert.Equal(1.4f, BubbleMath.Slowed(1f, 2f, 0.4f), 4);

    [Theory]
    [InlineData(0.35f, -165f)]
    [InlineData(0.30f, -220f)]
    [InlineData(0.5f, 0f)]
    public void MarkerX(float t, float x) => Assert.Equal(x, BubbleMath.MarkerX(t), 3);

    [Fact]
    public void MembershipReportsEnterAndLeave()
    {
        var m = new Membership<int>();
        var (e, l) = m.Update(new[] { 1, 2 });
        Assert.Equal(new[] { 1, 2 }, e.OrderBy(x => x));
        Assert.Empty(l);
        (e, l) = m.Update(new[] { 2, 3, 3 });
        Assert.Equal(new[] { 3 }, e);
        Assert.Equal(new[] { 1 }, l);
        Assert.Equal(new[] { 2, 3 }, m.Clear().OrderBy(x => x));
        Assert.Empty(m.Inside);
    }
}
