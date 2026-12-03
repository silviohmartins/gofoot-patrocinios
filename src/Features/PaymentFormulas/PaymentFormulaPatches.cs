using System;
using System.Collections.Generic;
using Godot;
using GoFootPatrocinios.Config;
using HarmonyLib;

namespace GoFootPatrocinios.Features.PaymentFormulas;

[HarmonyPatch(typeof(SponsorService))]
internal static class PaymentFormulaPatches
{
    [HarmonyPatch(nameof(SponsorService.CalculateMonthlyRetainer), new[] { typeof(int), typeof(long), typeof(int) })]
    [HarmonyPrefix]
    private static bool CalculateMonthlyRetainer_Prefix(int type, long value, int reputation, ref long __result)
    {
        if (!PaymentFormulasFeature.IsActive)
        {
            return true;
        }

        __result = PaymentCalculator.CalculateMonthlyRetainer(type, value, reputation, PatrociniosConfig.Current.PaymentFormulas);
        return false;
    }

    [HarmonyPatch(nameof(SponsorService.CalculateMatchPayment), new[] { typeof(int), typeof(long), typeof(int) })]
    [HarmonyPrefix]
    private static bool CalculateMatchPayment_Prefix(int type, long value, int attendance, ref long __result)
    {
        if (!PaymentFormulasFeature.IsActive)
        {
            return true;
        }

        __result = PaymentCalculator.CalculateMatchPayment(type, value, attendance, PatrociniosConfig.Current.PaymentFormulas);
        return false;
    }

    [HarmonyPatch(nameof(SponsorService.DescribePayment), new[] { typeof(int), typeof(long), typeof(int) })]
    [HarmonyPrefix]
    private static bool DescribePayment_Prefix(int type, long value, int reputation, ref string __result)
    {
        if (!PaymentFormulasFeature.IsActive)
        {
            return true;
        }

        PaymentFormulasConfig cfg = PatrociniosConfig.Current.PaymentFormulas;
        if (!cfg.TransparentUiDescription)
        {
            return true;
        }

        long monthly = PaymentCalculator.CalculateMonthlyRetainer(type, value, reputation, cfg);
        string monthlyText = MoneyFormatter.Format(monthly);

        switch (type)
        {
            case 2:
            {
                double perFanEuro = PaymentCalculator.GetEffectivePerFanEuro(value, cfg);
                string perFanText = FormatDecimalMoney(perFanEuro);
                __result = Loc.T("{monthly}/mês + {value}/torcedor", ("monthly", monthlyText), ("value", perFanText));
                return false;
            }
            case 3:
            {
                __result = Loc.T("{monthly}/mês + {value}% de cashback", ("monthly", monthlyText), ("value", value));
                return false;
            }
            default:
            {
                long perMatch = PaymentCalculator.CalculateMatchPayment(1, value, 0, cfg);
                string perMatchText = MoneyFormatter.Format(perMatch);
                __result = Loc.T("{monthly}/mês + {value}/jogo", ("monthly", monthlyText), ("value", perMatchText));
                return false;
            }
        }
    }

    [HarmonyPatch(nameof(SponsorService.ProcessPaymentForMatch))]
    [HarmonyPrefix]
    private static bool ProcessPaymentForMatch_Prefix(
        Dictionary<string, Variant> saveData,
        SponsorService.SponsorIndex sponsorIndex,
        string teamId,
        ref int attendance,
        string homeTeamId,
        string awayTeamId,
        ref long __result)
    {
        if (!PaymentFormulasFeature.IsActive || saveData == null || string.IsNullOrEmpty(teamId))
        {
            return true;
        }

        PaymentFormulasConfig cfg = PatrociniosConfig.Current.PaymentFormulas;

        SponsorService.SponsorIndex idx = sponsorIndex ?? SponsorService.BuildIndex(saveData);
        if (!idx.TryGet(teamId, out Godot.Collections.Dictionary<string, Variant> mapping))
        {
            return true;
        }

        if (cfg.EnforceContractExpirationOnMatch && SponsorService.GetContractMonthsRemaining(saveData, teamId) <= 0)
        {
            __result = 0L;
            return false;
        }

        int sponsorType = mapping.TryGetValue("type", out Variant typeVal) ? typeVal.AsInt32() : 1;
        if (sponsorType == 2)
        {
            attendance = PaymentCalculator.AdjustAttendanceForMatchSide(attendance, teamId, homeTeamId, awayTeamId, cfg);
        }

        return true;
    }

    private static string FormatDecimalMoney(double euroValue)
    {
        FinanceCurrency currency = MoneyFormatter.Current;
        double converted = currency == FinanceCurrency.Real ? euroValue * MoneyFormatter.RealExchangeRate : euroValue;
        string prefix = currency == FinanceCurrency.Real ? "R$ " : "€";

        if (Math.Abs(converted - Math.Round(converted)) < 0.005)
        {
            return $"{prefix}{Math.Round(converted).ToString("N0", Loc.Culture)}";
        }

        return $"{prefix}{converted.ToString("N2", Loc.Culture)}";
    }
}
