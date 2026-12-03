using System;
using System.Collections.Generic;
using Godot;
using GoFootPatrocinios.Config;
using HarmonyLib;

namespace GoFootPatrocinios.Features.MultiSlotSponsors;

[HarmonyPatch(typeof(SponsorService), nameof(SponsorService.ProcessMonthlyRetainers))]
internal static class MultiSlotMonthlyRetainerPatch
{
    [HarmonyPostfix]
    private static void ProcessMonthlyRetainers_Postfix(
        Dictionary<string, Variant> saveData,
        string yearMonth,
        ref int __result)
    {
        if (!MultiSlotSponsorsFeature.IsActive || saveData == null || string.IsNullOrWhiteSpace(yearMonth))
        {
            return;
        }

        Godot.Collections.Dictionary<string, Variant>? root = MultiSlotStore.GetRoot(saveData, createIfMissing: false);
        if (root == null || root.Count == 0)
        {
            return;
        }

        TeamService.TeamIndex teamIndex = TeamService.BuildIndex(saveData);
        string currentDate = MultiSlotStore.GetCurrentDate(saveData);

        foreach (Variant teamKeyVar in root.Keys)
        {
            string teamId = teamKeyVar.AsString();
            if (string.IsNullOrEmpty(teamId) || !teamIndex.TryGet(teamId, out Godot.Collections.Dictionary<string, Variant> team))
            {
                continue;
            }

            if (!root.TryGetValue(teamId, out Variant teamSlotsVar) || teamSlotsVar.VariantType != Variant.Type.Dictionary)
            {
                continue;
            }

            Godot.Collections.Dictionary<string, Variant> teamSlots = teamSlotsVar.AsGodotDictionary<string, Variant>();
            int rep = ClubEconomy.RoundedReputation(team);

            foreach (Variant slotKeyVar in teamSlots.Keys)
            {
                string slotId = slotKeyVar.AsString();
                if (!teamSlots.TryGetValue(slotId, out Variant contractVar) || contractVar.VariantType != Variant.Type.Dictionary)
                {
                    continue;
                }

                Godot.Collections.Dictionary<string, Variant> contract = contractVar.AsGodotDictionary<string, Variant>();
                if (MultiSlotStore.ReadString(contract, "last_retainer_month") == yearMonth)
                {
                    continue;
                }

                if (MultiSlotStore.GetMonthsRemaining(saveData, contract, currentDate) <= 0)
                {
                    continue;
                }

                int type = MultiSlotStore.ReadInt(contract, "type", 1);
                long value = MultiSlotStore.ReadLong(contract, "value", 0L);
                double share = MultiSlotStore.ReadDouble(contract, "revenue_share", 0.25);

                long masterMonthly = SponsorService.CalculateMonthlyRetainer(type, value, rep);
                long amount = MultiSlotCalculator.ScaleAmount(masterMonthly, share);
                if (amount <= 0)
                {
                    continue;
                }

                string slotName = MultiSlotStore.ReadString(contract, "slot_name", slotId);
                string sponsorName = MultiSlotStore.ReadString(contract, "sponsor_name", "Patrocinador");

                if (FinanceService.Credit(
                    saveData,
                    team,
                    amount,
                    FinanceCategory.Sponsorship,
                    LocText.Of($"Patrocínio mensal ({slotName} - {sponsorName})")))
                {
                    MultiSlotStore.ResetSeasonIfNeeded(saveData, contract);
                    contract["season_earned"] = MultiSlotStore.ReadLong(contract, "season_earned") + amount;
                    contract["total_earned"] = MultiSlotStore.ReadLong(contract, "total_earned") + amount;
                    contract["last_retainer_month"] = yearMonth;
                    __result++;
                }
            }
        }
    }
}

[HarmonyPatch(typeof(MatchFinanceService), nameof(MatchFinanceService.Apply))]
internal static class MultiSlotMatchPaymentPatch
{
    [HarmonyPostfix]
    private static void Apply_Postfix(
        Dictionary<string, Variant> saveData,
        IEnumerable<MatchEngine.LiveMatch> liveMatches)
    {
        if (!MultiSlotSponsorsFeature.IsActive || saveData == null || liveMatches == null)
        {
            return;
        }

        Godot.Collections.Dictionary<string, Variant>? root = MultiSlotStore.GetRoot(saveData, createIfMissing: false);
        if (root == null || root.Count == 0)
        {
            return;
        }

        string currentDate = MultiSlotStore.GetCurrentDate(saveData);
        double awayFactor = PatrociniosConfig.Current.PaymentFormulas.Enabled
            ? PatrociniosConfig.Current.PaymentFormulas.AwayAttendanceFactor
            : 1.0;

        foreach (MatchEngine.LiveMatch match in liveMatches)
        {
            if (match == null || match.Friendly)
            {
                continue;
            }

            PayTeamExtraSlots(saveData, root, match.HomeTeamId, match.Attendance, isAway: false, awayFactor, currentDate);
            PayTeamExtraSlots(saveData, root, match.AwayTeamId, match.Attendance, isAway: true, awayFactor, currentDate);
        }
    }

    private static void PayTeamExtraSlots(
        Dictionary<string, Variant> saveData,
        Godot.Collections.Dictionary<string, Variant> root,
        string teamId,
        int attendance,
        bool isAway,
        double awayFactor,
        string currentDate)
    {
        if (string.IsNullOrEmpty(teamId) || !root.TryGetValue(teamId, out Variant teamSlotsVar) || teamSlotsVar.VariantType != Variant.Type.Dictionary)
        {
            return;
        }

        Godot.Collections.Dictionary<string, Variant> teamSlots = teamSlotsVar.AsGodotDictionary<string, Variant>();
        foreach (Variant slotKeyVar in teamSlots.Keys)
        {
            string slotId = slotKeyVar.AsString();
            if (!teamSlots.TryGetValue(slotId, out Variant contractVar) || contractVar.VariantType != Variant.Type.Dictionary)
            {
                continue;
            }

            Godot.Collections.Dictionary<string, Variant> contract = contractVar.AsGodotDictionary<string, Variant>();
            if (MultiSlotStore.GetMonthsRemaining(saveData, contract, currentDate) <= 0)
            {
                continue;
            }

            int type = MultiSlotStore.ReadInt(contract, "type", 1);
            if (type == 3)
            {
                continue;
            }

            long value = MultiSlotStore.ReadLong(contract, "value", 0L);
            double share = MultiSlotStore.ReadDouble(contract, "revenue_share", 0.25);

            int effectiveAttendance = type == 2 && isAway
                ? (int)Math.Round(Math.Max(0, attendance) * Math.Clamp(awayFactor, 0.0, 1.0), MidpointRounding.AwayFromZero)
                : Math.Max(0, attendance);

            long masterMatchPay = SponsorService.CalculateMatchPayment(type, value, effectiveAttendance);
            long amount = MultiSlotCalculator.ScaleAmount(masterMatchPay, share);
            if (amount <= 0)
            {
                continue;
            }

            string slotName = MultiSlotStore.ReadString(contract, "slot_name", slotId);
            if (FinanceService.Credit(teamId, amount, FinanceCategory.Sponsorship, LocText.Of($"Patrocínio de partida ({slotName})")))
            {
                MultiSlotStore.ResetSeasonIfNeeded(saveData, contract);
                contract["season_earned"] = MultiSlotStore.ReadLong(contract, "season_earned") + amount;
                contract["total_earned"] = MultiSlotStore.ReadLong(contract, "total_earned") + amount;
            }
        }
    }
}

[HarmonyPatch(typeof(SponsorService), nameof(SponsorService.ApplyPlayerPurchaseCashback))]
internal static class MultiSlotCashbackPatch
{
    [HarmonyPostfix]
    private static void ApplyPlayerPurchaseCashback_Postfix(
        Dictionary<string, Variant> saveData,
        string teamId,
        Variant playerName,
        long purchaseValue,
        ref long __result)
    {
        if (!MultiSlotSponsorsFeature.IsActive || saveData == null || string.IsNullOrEmpty(teamId) || purchaseValue <= 0)
        {
            return;
        }

        Godot.Collections.Dictionary<string, Variant>? teamSlots = MultiSlotStore.GetTeamSlots(saveData, teamId, createIfMissing: false);
        if (teamSlots == null || teamSlots.Count == 0)
        {
            return;
        }

        string currentDate = MultiSlotStore.GetCurrentDate(saveData);
        foreach (Variant slotKeyVar in teamSlots.Keys)
        {
            string slotId = slotKeyVar.AsString();
            if (!teamSlots.TryGetValue(slotId, out Variant contractVar) || contractVar.VariantType != Variant.Type.Dictionary)
            {
                continue;
            }

            Godot.Collections.Dictionary<string, Variant> contract = contractVar.AsGodotDictionary<string, Variant>();
            if (MultiSlotStore.ReadInt(contract, "type", 1) != 3 ||
                MultiSlotStore.GetMonthsRemaining(saveData, contract, currentDate) <= 0)
            {
                continue;
            }

            long pct = MultiSlotStore.ReadLong(contract, "value", 0L);
            if (pct <= 0)
            {
                continue;
            }

            double share = MultiSlotStore.ReadDouble(contract, "revenue_share", 0.25);
            long rawCashback = purchaseValue * pct / 100L;
            long amount = MultiSlotCalculator.ScaleAmount(rawCashback, share);
            if (amount <= 0)
            {
                continue;
            }

            string slotName = MultiSlotStore.ReadString(contract, "slot_name", slotId);
            if (FinanceService.CreditSponsorCashback(
                teamId,
                amount,
                LocText.Of($"Cashback ({slotName}): {{player}}", ("player", playerName))))
            {
                MultiSlotStore.ResetSeasonIfNeeded(saveData, contract);
                contract["season_earned"] = MultiSlotStore.ReadLong(contract, "season_earned") + amount;
                contract["total_earned"] = MultiSlotStore.ReadLong(contract, "total_earned") + amount;
                __result += amount;
            }
        }
    }
}
