using System;
using System.Collections.Generic;
using GoFootPatrocinios.Config;

namespace GoFootPatrocinios.Features.PerformanceBonuses;

public readonly record struct MatchBonusBreakdown(
    long WinBonus,
    long AwayWinBonus,
    long CleanSheetBonus)
{
    public long Total => WinBonus + AwayWinBonus + CleanSheetBonus;

    public string BuildReason()
    {
        if (Total <= 0)
        {
            return string.Empty;
        }

        var parts = new List<string>(3);
        if (WinBonus > 0 && AwayWinBonus > 0)
        {
            parts.Add("vitória fora");
        }
        else if (WinBonus > 0)
        {
            parts.Add("vitória");
        }
        else if (AwayWinBonus > 0)
        {
            parts.Add("vitória fora");
        }

        if (CleanSheetBonus > 0)
        {
            parts.Add("sem sofrer gols");
        }

        return parts.Count > 0
            ? $"Bônus de patrocínio ({string.Join(" + ", parts)})"
            : "Bônus de patrocínio por desempenho";
    }
}

/// <summary>
/// Cálculo puro de bônus por desempenho em partidas oficiais (sem dependência de Godot).
/// </summary>
public static class PerformanceBonusCalculator
{
    public static MatchBonusBreakdown CalculateMatchBonus(
        long monthlyRetainer,
        int goalsFor,
        int goalsAgainst,
        bool isAway,
        bool isNeutralVenue,
        PerformanceBonusesConfig cfg)
    {
        if (monthlyRetainer <= 0 || cfg == null)
        {
            return default;
        }

        bool won = goalsFor > goalsAgainst;
        bool cleanSheet = goalsAgainst == 0;

        long winBonus = won && cfg.WinBonusPercentOfMonthly > 0
            ? RoundBonus(monthlyRetainer * cfg.WinBonusPercentOfMonthly)
            : 0L;

        long awayWinBonus = won && isAway && !isNeutralVenue && cfg.AwayWinExtraPercentOfMonthly > 0
            ? RoundBonus(monthlyRetainer * cfg.AwayWinExtraPercentOfMonthly)
            : 0L;

        long cleanSheetBonus = cleanSheet && cfg.CleanSheetBonusPercentOfMonthly > 0
            ? RoundBonus(monthlyRetainer * cfg.CleanSheetBonusPercentOfMonthly)
            : 0L;

        return new MatchBonusBreakdown(winBonus, awayWinBonus, cleanSheetBonus);
    }

    private static long RoundBonus(double raw)
        => Math.Max(0L, (long)Math.Round(raw, MidpointRounding.AwayFromZero));
}
