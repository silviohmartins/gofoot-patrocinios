using GoFootPatrocinios.Config;
using GoFootPatrocinios.Features.PerformanceBonuses;
using Xunit;

namespace GoFootPatrocinios.Tests;

public sealed class PerformanceBonusTests
{
    [Fact]
    public void AwayWinWithCleanSheet_CombinesAllThreeBonuses()
    {
        var cfg = new PerformanceBonusesConfig
        {
            WinBonusPercentOfMonthly = 0.08,
            CleanSheetBonusPercentOfMonthly = 0.04,
            AwayWinExtraPercentOfMonthly = 0.03
        };

        MatchBonusBreakdown result = PerformanceBonusCalculator.CalculateMatchBonus(
            monthlyRetainer: 500_000L,
            goalsFor: 2,
            goalsAgainst: 0,
            isAway: true,
            isNeutralVenue: false,
            cfg);

        Assert.Equal(40_000L, result.WinBonus);
        Assert.Equal(15_000L, result.AwayWinBonus);
        Assert.Equal(20_000L, result.CleanSheetBonus);
        Assert.Equal(75_000L, result.Total);
        Assert.Contains("vitória fora", result.BuildReason());
        Assert.Contains("sem sofrer gols", result.BuildReason());
    }

    [Fact]
    public void NeutralVenueWin_DoesNotAwardAwayExtraBonus()
    {
        var cfg = new PerformanceBonusesConfig();

        MatchBonusBreakdown result = PerformanceBonusCalculator.CalculateMatchBonus(
            monthlyRetainer: 200_000L,
            goalsFor: 3,
            goalsAgainst: 1,
            isAway: true,
            isNeutralVenue: true,
            cfg);

        Assert.Equal(16_000L, result.WinBonus);
        Assert.Equal(0L, result.AwayWinBonus);
        Assert.Equal(0L, result.CleanSheetBonus);
        Assert.Equal(16_000L, result.Total);
    }

    [Fact]
    public void GoallessDraw_AwardsCleanSheetOnly()
    {
        var cfg = new PerformanceBonusesConfig();

        MatchBonusBreakdown result = PerformanceBonusCalculator.CalculateMatchBonus(
            monthlyRetainer: 100_000L,
            goalsFor: 0,
            goalsAgainst: 0,
            isAway: false,
            isNeutralVenue: false,
            cfg);

        Assert.Equal(0L, result.WinBonus);
        Assert.Equal(0L, result.AwayWinBonus);
        Assert.Equal(4_000L, result.CleanSheetBonus);
        Assert.Equal(4_000L, result.Total);
    }

    [Fact]
    public void Defeat_AwardsZeroBonus()
    {
        var cfg = new PerformanceBonusesConfig();

        MatchBonusBreakdown result = PerformanceBonusCalculator.CalculateMatchBonus(
            monthlyRetainer: 300_000L,
            goalsFor: 1,
            goalsAgainst: 2,
            isAway: false,
            isNeutralVenue: false,
            cfg);

        Assert.Equal(0L, result.Total);
        Assert.Equal(string.Empty, result.BuildReason());
    }
}
