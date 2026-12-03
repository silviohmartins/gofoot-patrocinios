using System;
using System.Collections.Generic;
using System.Linq;
using GoFootPatrocinios.Config;

namespace GoFootPatrocinios.Features.MultiSlotSponsors;

public readonly record struct SlotBrandCandidate(
    string Id,
    string Name,
    int Type,
    int MinReputation,
    int MaxReputation);

/// <summary>
/// Cálculos puros de múltiplos slots de patrocínio (sem dependência de Godot).
/// </summary>
public static class MultiSlotCalculator
{
    public static long ScaleAmount(long masterAmount, double revenueShare)
    {
        if (masterAmount <= 0 || !double.IsFinite(revenueShare) || revenueShare <= 0)
        {
            return 0L;
        }

        double clampedShare = Math.Clamp(revenueShare, 0.05, 1.50);
        return Math.Max(0L, (long)Math.Round(masterAmount * clampedShare, MidpointRounding.AwayFromZero));
    }

    public static bool IsSlotUnlocked(SponsorSlotConfig slot, int reputation)
        => slot != null && reputation >= Math.Clamp(slot.MinReputation, 0, 100);

    public static int ComputeNextLevel(string? currentSponsorId, int currentLevel, string newSponsorId)
    {
        if (!string.IsNullOrEmpty(currentSponsorId) &&
            string.Equals(currentSponsorId, newSponsorId, StringComparison.Ordinal))
        {
            return Math.Clamp(currentLevel + 1, 1, 3);
        }

        return 1;
    }

    public static int GetMonthsRemaining(string? signedDate, string? currentDate, int contractMonths)
    {
        int duration = Math.Max(1, contractMonths);
        if (string.IsNullOrWhiteSpace(signedDate) || string.IsNullOrWhiteSpace(currentDate))
        {
            return duration;
        }

        if (!TryParseYearMonth(signedDate, out int startYear, out int startMonth) ||
            !TryParseYearMonth(currentDate, out int curYear, out int curMonth))
        {
            return duration;
        }

        int elapsed = (curYear - startYear) * 12 + (curMonth - startMonth);
        return Math.Max(0, duration - Math.Max(0, elapsed));
    }

    public static List<SlotBrandCandidate> FilterEligibleBrands(
        IReadOnlyList<SlotBrandCandidate> allBrands,
        int teamReputation,
        IReadOnlySet<string> usedBrandIds,
        bool allowSameBrandInMultipleSlots)
    {
        if (allBrands == null || allBrands.Count == 0)
        {
            return new List<SlotBrandCandidate>();
        }

        IEnumerable<SlotBrandCandidate> pool = allowSameBrandInMultipleSlots
            ? allBrands
            : allBrands.Where(b => !usedBrandIds.Contains(b.Id));

        List<SlotBrandCandidate> available = pool.ToList();
        if (available.Count == 0)
        {
            return available;
        }

        List<SlotBrandCandidate> inRange = available
            .Where(b => teamReputation >= b.MinReputation && teamReputation <= b.MaxReputation)
            .OrderByDescending(b => b.MaxReputation)
            .ThenBy(b => b.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (inRange.Count > 0)
        {
            return inRange;
        }

        return available
            .OrderBy(b => DistanceToRange(teamReputation, b.MinReputation, b.MaxReputation))
            .ThenBy(b => b.Name, StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToList();
    }

    private static int DistanceToRange(int value, int min, int max)
    {
        if (value < min) return min - value;
        if (value > max) return value - max;
        return 0;
    }

    private static bool TryParseYearMonth(string dateStr, out int year, out int month)
    {
        year = 0;
        month = 0;
        if (dateStr.Length < 7)
        {
            return false;
        }

        return int.TryParse(dateStr.AsSpan(0, 4), out year)
               && int.TryParse(dateStr.AsSpan(5, 2), out month)
               && month >= 1 && month <= 12;
    }
}
