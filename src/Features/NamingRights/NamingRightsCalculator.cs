using System;
using System.Linq;
using GoFootPatrocinios.Config;

namespace GoFootPatrocinios.Features.NamingRights;

/// <summary>
/// Cálculos puros de Naming Rights dinâmicos por reputação e validação de durações (sem dependência de Godot).
/// </summary>
public static class NamingRightsCalculator
{
    public const long VanillaAnnualPayment = 5_000_000L;
    private const long RoundingStep = 50_000L;

    public static long CalculateAnnualPayment(int reputation, NamingRightsConfig cfg)
    {
        if (cfg == null)
        {
            return VanillaAnnualPayment;
        }

        int rep = Math.Clamp(reputation, 0, 100);
        int minRep = Math.Clamp(cfg.MinReputation, 0, 100);
        long basePay = Math.Max(50_000L, cfg.BaseAnnualPaymentAtMinRep);
        long maxPay = Math.Max(basePay, cfg.MaxAnnualPaymentAtRep100);

        if (minRep >= 100 || rep <= minRep)
        {
            return RoundToStep(basePay);
        }

        double t = Math.Clamp((double)(rep - minRep) / (100.0 - minRep), 0.0, 1.0);
        double raw = basePay + (maxPay - basePay) * t;
        return Math.Max(RoundingStep, RoundToStep((long)Math.Round(raw, MidpointRounding.AwayFromZero)));
    }

    public static bool IsEligibleForOffer(int reputation, NamingRightsConfig cfg)
    {
        if (cfg == null)
        {
            return reputation >= 65;
        }

        return reputation >= Math.Clamp(cfg.MinReputation, 0, 100);
    }

    public static bool IsValidDuration(int years, NamingRightsConfig cfg)
    {
        if (years <= 0)
        {
            return false;
        }

        // Mantém compatibilidade com mensagens pendentes geradas no vanilla (1, 3 ou 5 anos).
        if (years is 1 or 3 or 5)
        {
            return true;
        }

        return cfg?.DurationOptionsYears != null && cfg.DurationOptionsYears.Contains(years);
    }

    public static int PickDuration(double roll01, NamingRightsConfig cfg)
    {
        int[] options = cfg?.DurationOptionsYears is { Length: > 0 }
            ? cfg.DurationOptionsYears
            : [1, 3, 5];

        int idx = Math.Clamp((int)(Math.Clamp(roll01, 0.0, 0.999999) * options.Length), 0, options.Length - 1);
        return options[idx];
    }

    private static long RoundToStep(long value)
        => (long)Math.Round(value / (double)RoundingStep, MidpointRounding.AwayFromZero) * RoundingStep;
}
