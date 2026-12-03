using System;
using GoFootPatrocinios.Config;

namespace GoFootPatrocinios.Features.ContractManagement;

/// <summary>
/// Cálculos puros de multa rescisória, sugestão segura de renovação e probabilidade de aceite (sem dependência de Godot).
/// </summary>
public static class ContractActionCalculator
{
    public const long MaxCashbackRenewalPercent = 15L;

    public static long CalculateTerminationFee(
        long monthlyRetainer,
        int monthsRemaining,
        ContractManagementConfig cfg)
    {
        if (monthsRemaining <= 0 || cfg == null)
        {
            return 0L;
        }

        long remainingEstimated = Math.Max(0L, monthlyRetainer) * monthsRemaining;
        long proportionalFee = (long)Math.Round(
            remainingEstimated * Math.Max(0.0, cfg.TerminationFeePercentOfRemaining),
            MidpointRounding.AwayFromZero);

        return Math.Max(Math.Max(0L, cfg.MinimumTerminationFee), proportionalFee);
    }

    /// <summary>
    /// Corrige a sugestão de renovação para Tipo 3 (cashback em %), onde o jogo base somava +1000 por engano.
    /// </summary>
    public static long SuggestSafeRenewalValue(int type, long currentValue, int monthsRemaining, int reputation)
    {
        if (currentValue <= 0)
        {
            return 0L;
        }

        int monthsElapsed = Math.Clamp(12 - monthsRemaining, 0, 12);
        int rep = Math.Clamp(reputation, 0, 100);
        double factor = Math.Clamp(
            0.04 + monthsElapsed / 12.0 * 0.08 + rep / 100.0 * 0.04,
            0.05,
            0.18);

        return type switch
        {
            2 => Math.Max(currentValue + 1L, (long)Math.Ceiling(currentValue * (1.0 + factor))),
            3 => Math.Min(MaxCashbackRenewalPercent, currentValue + 1L),
            _ => Math.Max(currentValue + 1000L, (long)Math.Ceiling(currentValue * (1.0 + factor) / 1000.0) * 1000L)
        };
    }

    /// <summary>
    /// Espelha a fórmula de chance de aceite de SponsorService.TryRenewContract para exibir feedback transparente na UI.
    /// </summary>
    public static double EstimateRenewalChance(long currentValue, long proposedValue, int monthsRemaining)
    {
        if (currentValue <= 0 || proposedValue <= 0)
        {
            return 0.0;
        }

        int monthsElapsed = Math.Clamp(12 - monthsRemaining, 0, 12);
        double baseTime = 0.12 + monthsElapsed / 12.0 * 0.68;
        double increaseRatio = Math.Max(0.0, (double)(proposedValue - currentValue) / currentValue);
        double penalty = 1.0 / (1.0 + increaseRatio * 2.6);
        return Math.Clamp(baseTime * penalty, 0.03, 0.90);
    }
}
