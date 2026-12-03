using System.Collections.Generic;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Features.MultiSlotSponsors;
using Xunit;

namespace GoFootPatrocinios.Tests;

public sealed class MultiSlotTests
{
    [Fact]
    public void ScaleAmount_AppliesShareSafely()
    {
        Assert.Equal(450_000L, MultiSlotCalculator.ScaleAmount(1_000_000L, 0.45));
        Assert.Equal(220_000L, MultiSlotCalculator.ScaleAmount(1_000_000L, 0.22));
        Assert.Equal(0L, MultiSlotCalculator.ScaleAmount(0L, 0.50));
    }

    [Fact]
    public void GetMonthsRemaining_ComputesCalendarMonthDifference()
    {
        Assert.Equal(12, MultiSlotCalculator.GetMonthsRemaining("2026-01-15", "2026-01-28", 12));
        Assert.Equal(7, MultiSlotCalculator.GetMonthsRemaining("2026-01-15", "2026-06-01", 12));
        Assert.Equal(0, MultiSlotCalculator.GetMonthsRemaining("2026-01-15", "2027-02-01", 12));
    }

    [Fact]
    public void FilterEligibleBrands_ExcludesActiveBrandsWhenDuplicationDisabled()
    {
        var pool = new List<SlotBrandCandidate>
        {
            new("master_brand", "Master", 2, 50, 100),
            new("sleeve_brand", "Manga", 1, 50, 100),
            new("free_brand", "Livre", 1, 50, 100)
        };
        var used = new HashSet<string> { "master_brand", "sleeve_brand" };

        List<SlotBrandCandidate> noDup = MultiSlotCalculator.FilterEligibleBrands(pool, 75, used, allowSameBrandInMultipleSlots: false);
        Assert.Single(noDup);
        Assert.Equal("free_brand", noDup[0].Id);

        List<SlotBrandCandidate> withDup = MultiSlotCalculator.FilterEligibleBrands(pool, 75, used, allowSameBrandInMultipleSlots: true);
        Assert.Equal(3, withDup.Count);
    }

    [Fact]
    public void ComputeNextLevel_IncrementsOnSameBrandAndResetsOnSwitch()
    {
        Assert.Equal(2, MultiSlotCalculator.ComputeNextLevel("brand_a", 1, "brand_a"));
        Assert.Equal(3, MultiSlotCalculator.ComputeNextLevel("brand_a", 3, "brand_a"));
        Assert.Equal(1, MultiSlotCalculator.ComputeNextLevel("brand_a", 3, "brand_b"));
        Assert.Equal(1, MultiSlotCalculator.ComputeNextLevel(null, 0, "brand_a"));
    }
}
