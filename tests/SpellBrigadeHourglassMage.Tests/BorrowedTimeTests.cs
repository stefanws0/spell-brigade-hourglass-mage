namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class BorrowedTimeTests
{
    private static readonly BorrowedTimeSettings S = new();

    [Fact]
    public void DefaultsMatchTheSpec()
    {
        Assert.Equal(2.5f, S.Cooldown);
        Assert.Equal(1, S.Bolts);
        Assert.Equal(3f, S.ClockDuration);
        Assert.Equal(0.4f, S.BankShare);
        Assert.Equal(5f, S.BankCapMultiplier);
        Assert.Equal(0.5f, S.SplashShare);
        Assert.Equal(2.5f, S.SplashRadius);
    }

    [Fact]
    public void FireRateIsOneOverTheCooldown()
    {
        Assert.Equal(0.4f, BorrowedTimeMath.FireRateFor(2.5f), 5);
        Assert.Equal(100f, BorrowedTimeMath.FireRateFor(0f));
    }

    [Fact]
    public void BankTakesItsShareOfEveryHit()
    {
        float bank = 0f, cap = BorrowedTimeMath.Cap(100f, 5f);
        bank = BorrowedTimeMath.AddToBank(bank, 50f, 0.4f, cap);
        bank = BorrowedTimeMath.AddToBank(bank, 25f, 0.4f, cap);
        Assert.Equal(30f, bank, 4);
    }

    [Fact]
    public void BankStopsAtFiveTimesMaxHealthAtPin()
    {
        float cap = BorrowedTimeMath.Cap(100f, 5f);
        Assert.Equal(500f, cap);
        float bank = BorrowedTimeMath.AddToBank(490f, 1000f, 0.4f, cap);
        Assert.Equal(500f, bank);
    }

    [Fact]
    public void BankIgnoresHealingAndJunk()
    {
        Assert.Equal(10f, BorrowedTimeMath.AddToBank(10f, -20f, 0.4f, 500f));
        Assert.Equal(10f, BorrowedTimeMath.AddToBank(10f, float.NaN, 0.4f, 500f));
        Assert.Equal(10f, BorrowedTimeMath.AddToBank(10f, float.PositiveInfinity, 0.4f, 500f));
    }

    [Fact]
    public void SplashIsHalfTheBank()
    {
        Assert.Equal(60f, BorrowedTimeMath.Splash(120f, 0.5f));
        Assert.Equal(0f, BorrowedTimeMath.Splash(-5f, 0.5f));
    }

    [Fact]
    public void StatsScaleDurationAndRadius()
    {
        Assert.Equal(4.5f, BorrowedTimeMath.ScaleByStat(3f, 1.5f, 1f), 4);   // +50 % Lifetime
        Assert.Equal(3.75f, BorrowedTimeMath.ScaleByStat(2.5f, 3f, 2f), 4);  // +50 % Size
        Assert.Equal(3f, BorrowedTimeMath.ScaleByStat(3f, 1f, 0f));          // unknown base: unscaled
    }

    [Fact]
    public void FillIsTheBankAgainstRemainingHealth()
    {
        Assert.Equal(0f, BorrowedTimeMath.Fill(0f, 100f));
        Assert.Equal(0.25f, BorrowedTimeMath.Fill(25f, 100f), 4);
        Assert.Equal(1f, BorrowedTimeMath.Fill(250f, 100f));
        Assert.Equal(1f, BorrowedTimeMath.Fill(5f, 0f));
    }

    [Fact]
    public void ProgressRunsFromPinToTwelve()
    {
        Assert.Equal(0f, BorrowedTimeMath.Progress(10f, 10f, 3f));
        Assert.Equal(0.5f, BorrowedTimeMath.Progress(11.5f, 10f, 3f), 4);
        Assert.Equal(1f, BorrowedTimeMath.Progress(20f, 10f, 3f));
    }

    [Fact]
    public void OneClockPerEnemyPerHoratio()
    {
        var book = new ClockBook<string>();
        Assert.NotNull(book.TryPin(1, 7, 0f, 3f, 100f, 5f, "a"));
        Assert.Null(book.TryPin(1, 7, 1f, 3f, 100f, 5f, "re-hit")); // a re-hit only deals its hit damage
        Assert.NotNull(book.TryPin(1, 8, 1f, 3f, 100f, 5f, "second Horatio"));
        Assert.NotNull(book.TryPin(2, 7, 1f, 3f, 100f, 5f, "other enemy"));
        Assert.Equal(3, book.Count);
    }

    [Fact]
    public void DamageBanksIntoEveryClockOnThatEnemyOnly()
    {
        var book = new ClockBook<int>();
        var a = book.TryPin(1, 7, 0f, 3f, 100f, 5f, 0)!;
        var b = book.TryPin(1, 8, 0f, 3f, 100f, 5f, 0)!;
        var other = book.TryPin(2, 7, 0f, 3f, 100f, 5f, 0)!;
        Assert.Equal(2, book.Bank(1, 50f, 0.4f));
        Assert.Equal(0, book.Bank(3, 50f, 0.4f));
        Assert.Equal(20f, a.Bank, 4);
        Assert.Equal(20f, b.Bank, 4);
        Assert.Equal(0f, other.Bank);
    }

    [Fact]
    public void ClockCapComesFromMaxHealthAtPin()
    {
        var book = new ClockBook<int>();
        var c = book.TryPin(1, 7, 0f, 3f, 40f, 5f, 0)!;
        book.Bank(1, 10_000f, 0.4f);
        Assert.Equal(200f, c.Bank);
    }

    [Fact]
    public void ClocksComeDueAtTwelveEarliestFirst()
    {
        var book = new ClockBook<string>();
        book.TryPin(1, 7, 1f, 3f, 100f, 5f, "late");
        book.TryPin(2, 7, 0f, 3f, 100f, 5f, "early");
        book.TryPin(3, 7, 2f, 3f, 100f, 5f, "not yet");
        Assert.Empty(book.TakeDue(2.9f));
        var due = book.TakeDue(4.5f);
        Assert.Equal(new[] { "early", "late" }, due.ConvertAll(c => c.Payload));
        Assert.Equal(1, book.Count);
        Assert.False(book.HasEnemy(1));
        Assert.True(book.HasEnemy(3));
    }

    [Fact]
    public void AnEnemyThatDiesEarlyJustLosesItsClocks()
    {
        var book = new ClockBook<int>();
        book.TryPin(1, 7, 0f, 3f, 100f, 5f, 0);
        book.TryPin(1, 8, 0f, 3f, 100f, 5f, 0);
        Assert.Equal(2, book.RemoveEnemy(1).Count);
        Assert.Equal(0, book.Count);
        Assert.Empty(book.TakeDue(100f));
        Assert.NotNull(book.TryPin(1, 7, 5f, 3f, 100f, 5f, 0)); // a new enemy at the same address can be clocked again
    }

    [Fact]
    public void BurstMathEndToEnd()
    {
        // 100 hp enemy clocked; takes 60 from a teammate and 90 from burn ticks before 12
        var book = new ClockBook<int>();
        var c = book.TryPin(1, 7, 0f, S.ClockDuration, 100f, S.BankCapMultiplier, 0)!;
        book.Bank(1, 60f, S.BankShare);
        book.Bank(1, 90f, S.BankShare);
        var due = book.TakeDue(S.ClockDuration);
        Assert.Single(due);
        Assert.Equal(60f, c.Bank, 3);                                  // 40 % of 150
        Assert.Equal(30f, BorrowedTimeMath.Splash(c.Bank, S.SplashShare), 3);
    }

    [Fact]
    public void DescriptionUsesTheSettings()
    {
        var d = SpellTexts.Description(S);
        Assert.Contains("3 s", d);
        Assert.Contains("40%", d);
        Assert.Contains("50%", d);
        Assert.Contains("2.5 m", d);
    }
}
