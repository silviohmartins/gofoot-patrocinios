using GoFootPatrocinios.Config;
using GoFootPatrocinios.Features.NamingRights;
using Xunit;

namespace GoFootPatrocinios.Tests;

public sealed class NamingRightsTests
{
    [Fact]
    public void CalculateAnnualPayment_ScalesSmoothlyAndRoundsTo50k()
    {
        var cfg = new NamingRightsConfig
        {
            MinReputation = 55,
            BaseAnnualPaymentAtMinRep = 1_500_000L,
            MaxAnnualPaymentAtRep100 = 12_000_000L
        };

        long atMin = NamingRightsCalculator.CalculateAnnualPayment(55, cfg);
        long atMid = NamingRightsCalculator.CalculateAnnualPayment(70, cfg);
        long atMax = NamingRightsCalculator.CalculateAnnualPayment(100, cfg);

        Assert.Equal(1_500_000L, atMin);
        Assert.Equal(5_000_000L, atMid);
        Assert.Equal(12_000_000L, atMax);
        Assert.Equal(0L, atMid % 50_000L);
    }

    [Fact]
    public void DurationValidation_AcceptsConfiguredAndVanillaDurations()
    {
        var cfg = new NamingRightsConfig { DurationOptionsYears = [2, 4, 6] };

        Assert.True(NamingRightsCalculator.IsValidDuration(2, cfg));
        Assert.True(NamingRightsCalculator.IsValidDuration(4, cfg));
        Assert.True(NamingRightsCalculator.IsValidDuration(3, cfg)); // compatibilidade vanilla
        Assert.False(NamingRightsCalculator.IsValidDuration(7, cfg));
        Assert.False(NamingRightsCalculator.IsValidDuration(0, cfg));
        Assert.Equal(2, NamingRightsCalculator.PickDuration(0.0, cfg));
        Assert.Equal(6, NamingRightsCalculator.PickDuration(0.99, cfg));
    }
}
