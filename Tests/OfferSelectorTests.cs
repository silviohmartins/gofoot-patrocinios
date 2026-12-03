using System;
using System.Collections.Generic;
using System.Linq;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Features.OfferGeneration;
using Xunit;

namespace GoFootPatrocinios.Tests;

public sealed class OfferSelectorTests
{
    private static readonly List<OfferCandidate> SamplePool =
    [
        new("type1_a", 1, 40, 100),
        new("type1_b", 1, 40, 100),
        new("type2_a", 2, 40, 100),
        new("type2_b", 2, 40, 100),
        new("type2_c", 2, 40, 100),
        new("type3_a", 3, 40, 100)
    ];

    [Fact]
    public void SelectOffers_GuaranteesTypeVarietyAndKeepsCurrentSponsorFirst()
    {
        var cfg = new OfferGenerationConfig
        {
            OfferCount = 4,
            GuaranteeTypeVariety = true,
            KeepCurrentSponsorInSlotOne = true
        };

        List<SelectedOffer> offers = OfferSelector.SelectOffers(
            SamplePool,
            teamReputation: 70,
            currentSponsorId: "type2_a",
            currentLevel: 1,
            cfg,
            new Random(42));

        Assert.Equal(4, offers.Count);
        Assert.Equal("type2_a", offers[0].Id);
        Assert.Equal(2, offers[0].OfferedLevel);

        HashSet<int> types = offers
            .Select(o => SamplePool.First(p => p.Id == o.Id).Type)
            .ToHashSet();
        Assert.Contains(1, types);
        Assert.Contains(2, types);
        Assert.Contains(3, types);
    }

    [Fact]
    public void SelectOffers_FallsBackToNearestSponsorsWhenEligiblePoolIsSmall()
    {
        var narrowPool = new List<OfferCandidate>
        {
            new("near_low", 1, 20, 35),
            new("exact_1", 2, 40, 50),
            new("near_high", 3, 55, 70),
            new("far_high", 2, 85, 100)
        };

        var cfg = new OfferGenerationConfig
        {
            OfferCount = 3,
            GuaranteeTypeVariety = false
        };

        List<SelectedOffer> offers = OfferSelector.SelectOffers(
            narrowPool,
            teamReputation: 45,
            currentSponsorId: null,
            currentLevel: 0,
            cfg,
            new Random(7));

        Assert.Equal(3, offers.Count);
        Assert.Contains(offers, o => o.Id == "exact_1");
        Assert.DoesNotContain(offers, o => o.Id == "far_high");
    }
}
