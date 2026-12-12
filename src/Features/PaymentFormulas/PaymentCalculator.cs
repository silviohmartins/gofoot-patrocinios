using System;
using GoFootPatrocinios.Config;

namespace GoFootPatrocinios.Features.PaymentFormulas;

/// <summary>
/// Cálculos puros de mensalidade, pagamento por jogo e ajuste de público visitante (sem dependência de Godot).
/// </summary>
public static class PaymentCalculator
{
    public const double VanillaType1MatchRate = 0.40;
    public const double VanillaType2MatchRate = 0.15;

    public static double SizeRatio(int reputation)
        => Math.Clamp(reputation / 70.0, 0.0, 1.0);

    public static long CalculateMonthlyRetainer(int type, long value, int reputation, PaymentFormulasConfig cfg)
    {
        if (value <= 0)
        {
            return 0L;
        }

        int rep = Math.Clamp(reputation, 0, 100);
        double sizeRatio = SizeRatio(rep);

        if (!cfg.RebalanceFormulas)
        {
            double vanillaBase = type switch
            {
                2 => value * (5000.0 + rep * 400.0),
                3 => 50000.0 + rep * 2000.0,
                _ => value * 2.0
            };
            return (long)Math.Round(vanillaBase * sizeRatio, MidpointRounding.AwayFromZero);
        }

        double rebalancedBase = type switch
        {
            2 => value * (5000.0 + rep * 400.0),
            3 => (cfg.Type3MonthlyBase + rep * cfg.Type3MonthlyPerReputation) *
                 (1.0 + Math.Max(0L, value - 3L) * cfg.Type3ValueScalePerPercent),
            _ => value * (cfg.Type1MonthlyBaseMultiplier + (rep / 100.0) * cfg.Type1MonthlyRepSlope)
        };

        return Math.Max(0L, (long)Math.Round(rebalancedBase * sizeRatio, MidpointRounding.AwayFromZero));
    }

    public static long CalculateMatchPayment(int type, long value, int attendance, PaymentFormulasConfig cfg)
    {
        if (value <= 0)
        {
            return 0L;
        }

        int safeAttendance = Math.Max(0, attendance);

        if (!cfg.RebalanceFormulas)
        {
            return type switch
            {
                2 => value * safeAttendance * 15L / 100L,
                3 => 0L,
                _ => value * 40L / 100L
            };
        }

        return type switch
        {
            2 => Math.Max(0L, (long)Math.Round(value * (double)safeAttendance * cfg.Type2MatchRate, MidpointRounding.AwayFromZero)),
            3 => 0L,
            _ => Math.Max(0L, (long)Math.Round(value * cfg.Type1MatchRate, MidpointRounding.AwayFromZero))
        };
    }

    public static double GetEffectivePerFanEuro(long value, PaymentFormulasConfig cfg)
    {
        if (value <= 0)
        {
            return 0.0;
        }

        double rate = cfg.RebalanceFormulas ? cfg.Type2MatchRate : VanillaType2MatchRate;
        return value * rate;
    }

    public static decimal GetEffectivePerFanEuroDecimal(long value, PaymentFormulasConfig cfg)
    {
        if (value <= 0)
        {
            return 0m;
        }

        decimal rate = cfg.RebalanceFormulas ? (decimal)cfg.Type2MatchRate : 0.15m;
        return value * rate;
    }

    public static int AdjustAttendanceForMatchSide(
        int attendance,
        string teamId,
        string homeTeamId,
        string awayTeamId,
        PaymentFormulasConfig cfg)
    {
        if (attendance <= 0)
        {
            return 0;
        }

        bool isAwayTeam = !string.IsNullOrEmpty(awayTeamId)
                          && string.Equals(teamId, awayTeamId, StringComparison.Ordinal)
                          && !string.Equals(teamId, homeTeamId, StringComparison.Ordinal);

        if (!isAwayTeam)
        {
            return attendance;
        }

        double factor = Math.Clamp(cfg.AwayAttendanceFactor, 0.0, 1.0);
        return (int)Math.Round(attendance * factor, MidpointRounding.AwayFromZero);
    }
}
