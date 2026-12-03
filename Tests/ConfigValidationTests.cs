using System.Collections.Generic;
using GoFootPatrocinios.Config;
using Xunit;

namespace GoFootPatrocinios.Tests;

public sealed class ConfigValidationTests
{
    [Fact]
    public void CreateDefault_AllFeaturesEnabledWithValidDefaults()
    {
        PatrociniosConfig cfg = PatrociniosConfig.CreateDefault();

        Assert.True(cfg.CustomCatalog.Enabled);
        Assert.True(cfg.CustomLogos.Enabled);
        Assert.True(cfg.PaymentFormulas.Enabled);
        Assert.True(cfg.PerformanceBonuses.Enabled);
        Assert.True(cfg.OfferGeneration.Enabled);
        Assert.True(cfg.MultiSlotSponsors.Enabled);
        Assert.True(cfg.ContractManagement.Enabled);
        Assert.True(cfg.NamingRights.Enabled);
        Assert.True(cfg.JobChangeSponsorReset.Enabled);
        Assert.Equal(4, cfg.MultiSlotSponsors.ExtraSlots.Count);
    }

    [Fact]
    public void ValidateAndNormalize_ClampsOutOfRangeValuesAndDropsInvalidSlots()
    {
        var raw = new PatrociniosConfig
        {
            PaymentFormulas = new PaymentFormulasConfig
            {
                Type1MatchRate = double.NaN,
                Type2MatchRate = 99.0,
                AwayAttendanceFactor = -0.5
            },
            OfferGeneration = new OfferGenerationConfig { OfferCount = 99 },
            MultiSlotSponsors = new MultiSlotSponsorsConfig
            {
                ExtraSlots =
                [
                    new SponsorSlotConfig { Id = "master", DisplayName = "Proibido", RevenueShare = 1.0 },
                    new SponsorSlotConfig { Id = "sleeve", DisplayName = "Manga", RevenueShare = 0.25 },
                    new SponsorSlotConfig { Id = "SLEEVE", DisplayName = "Duplicado", RevenueShare = 0.30 },
                    new SponsorSlotConfig { Id = "   ", DisplayName = "Vazio", RevenueShare = 0.20 }
                ]
            },
            NamingRights = new NamingRightsConfig
            {
                MinReputation = 150,
                AnnualOfferChance = 5.0,
                BaseAnnualPaymentAtMinRep = 5_000_000,
                MaxAnnualPaymentAtRep100 = 1_000_000,
                DurationOptionsYears = [-1, 0, 2, 2, 5, 99]
            }
        };

        var warnings = new List<string>();
        PatrociniosConfig normalized = PatrociniosConfig.ValidateAndNormalize(raw, warnings.Add);

        Assert.Equal(0.35, normalized.PaymentFormulas.Type1MatchRate);
        Assert.Equal(2.0, normalized.PaymentFormulas.Type2MatchRate);
        Assert.Equal(0.0, normalized.PaymentFormulas.AwayAttendanceFactor);
        Assert.Equal(8, normalized.OfferGeneration.OfferCount);
        Assert.Single(normalized.MultiSlotSponsors.ExtraSlots);
        Assert.Equal("sleeve", normalized.MultiSlotSponsors.ExtraSlots[0].Id);
        Assert.Equal(100, normalized.NamingRights.MinReputation);
        Assert.Equal(1.0, normalized.NamingRights.AnnualOfferChance);
        Assert.Equal(5_000_000, normalized.NamingRights.MaxAnnualPaymentAtRep100);
        Assert.Equal([2, 5], normalized.NamingRights.DurationOptionsYears);
        Assert.Equal(3, warnings.Count);
    }
}
