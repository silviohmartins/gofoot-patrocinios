using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using GoFootPatrocinios.Config;
using HarmonyLib;

namespace GoFootPatrocinios.Features.NamingRights;

[HarmonyPatch(typeof(StadiumNamingRightsService))]
internal static class NamingRightsPatches
{
    private const string AnnualPaymentKey = "naming_annual_payment";

    private static readonly MethodInfo? UpdateContractMethod =
        AccessTools.Method(typeof(StadiumNamingRightsService), "UpdateContract");
    private static readonly MethodInfo? PayMethod =
        AccessTools.Method(typeof(StadiumNamingRightsService), "Pay");
    private static readonly MethodInfo? IsManagedMethod =
        AccessTools.Method(typeof(StadiumNamingRightsService), "IsManaged");
    private static readonly MethodInfo? NotifyMethod =
        AccessTools.Method(typeof(StadiumNamingRightsService), "Notify");

    [HarmonyPatch(nameof(StadiumNamingRightsService.StartYear))]
    [HarmonyPrefix]
    private static bool StartYear_Prefix(Dictionary<string, Variant> save, int year)
    {
        if (!NamingRightsFeature.IsActive || save == null)
        {
            return true;
        }

        NamingRightsConfig cfg = PatrociniosConfig.Current.NamingRights;
        HashSet<string> teamIds = HumanCoachService.GetTeamIds(save);
        string playerTeamId = CompetitionValues.Text(save, "player_team_id");
        if (!string.IsNullOrEmpty(playerTeamId))
        {
            teamIds.Add(playerTeamId);
        }

        string[] brands = SponsorCatalog.GetAll()
            .Select(s => CompetitionValues.Text(s, "name"))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        foreach (string teamId in teamIds)
        {
            if (!TeamService.TryGetTeam(save, teamId, out Godot.Collections.Dictionary<string, Variant> team))
            {
                continue;
            }

            Godot.Collections.Dictionary<string, Variant>? stadium = StadiumService.Embedded(team);
            if (stadium == null || CompetitionValues.Int(stadium, "naming_checked_year") >= year)
            {
                continue;
            }

            stadium["naming_checked_year"] = year;

            bool hasActiveContract = UpdateContractMethod != null
                && UpdateContractMethod.Invoke(null, [save, team, stadium, year]) is true;
            if (hasActiveContract)
            {
                continue;
            }

            int rep = CompetitionValues.Int(team, "reputacao");
            if (!NamingRightsCalculator.IsEligibleForOffer(rep, cfg) || brands.Length == 0)
            {
                continue;
            }

            string idempotencyKey = $"naming:{CompetitionValues.Text(team, "id")}:{year}";
            var rng = new CompetitionRandom(CompetitionValues.Text(save, "simulation_seed") + ":" + idempotencyKey);
            if (rng.NextDouble() >= cfg.AnnualOfferChance)
            {
                continue;
            }

            int years = NamingRightsCalculator.PickDuration(rng.NextDouble(), cfg);
            string brand = brands[(int)(rng.NextDouble() * brands.Length)];
            long annualPayment = NamingRightsCalculator.CalculateAnnualPayment(rep, cfg);

            MessageService.Queue(
                save,
                "stadium_naming_rights",
                new Dictionary<string, Variant>
                {
                    ["brand"] = brand,
                    ["years"] = LocText.Plural(years, "{n} ano", "{n} anos"),
                    ["until"] = (year + years - 1).ToString(),
                    ["annual_payment"] = LocText.Money(annualPayment)
                },
                idempotencyKey,
                new Godot.Collections.Dictionary<string, Variant>
                {
                    ["team_id"] = CompetitionValues.Text(team, "id"),
                    ["naming_brand"] = brand,
                    ["naming_year"] = year,
                    ["naming_years"] = years,
                    [AnnualPaymentKey] = annualPayment
                });
        }

        return false;
    }

    [HarmonyPatch(nameof(StadiumNamingRightsService.Respond))]
    [HarmonyPrefix]
    private static bool Respond_Prefix(
        Dictionary<string, Variant> save,
        Godot.Collections.Dictionary<string, Variant> message,
        bool accepted,
        ref MessageService.ResponseResult __result)
    {
        if (!NamingRightsFeature.IsActive || save == null || message == null)
        {
            return true;
        }

        string teamId = CompetitionValues.Text(message, "team_id");
        if (!TeamService.TryGetTeam(save, teamId, out Godot.Collections.Dictionary<string, Variant> team) ||
            !IsTeamManaged(save, CompetitionValues.Text(team, "id")))
        {
            __result = new MessageService.ResponseResult(
                Changed: false,
                SuccessorPending: false,
                LocText.Of("A proposta pertence a outro clube."));
            return false;
        }

        if (!accepted)
        {
            __result = new MessageService.ResponseResult(
                Changed: true,
                SuccessorPending: false,
                LocText.Of("Proposta de naming rights recusada."));
            return false;
        }

        Godot.Collections.Dictionary<string, Variant>? stadium = StadiumService.Embedded(team);
        int year = CompetitionValues.Int(message, "naming_year");
        int years = CompetitionValues.Int(message, "naming_years");
        NamingRightsConfig cfg = PatrociniosConfig.Current.NamingRights;

        bool invalid = stadium == null
                       || CompetitionValues.Int(save, "current_year") != year
                       || CompetitionValues.Int(stadium, "naming_until") >= year
                       || !NamingRightsCalculator.IsValidDuration(years, cfg);

        if (invalid)
        {
            __result = new MessageService.ResponseResult(
                Changed: false,
                SuccessorPending: false,
                LocText.Of("Esta proposta não está mais disponível."));
            return false;
        }

        long annualPayment = ReadLong(message, AnnualPaymentKey, 0L);
        if (annualPayment <= 0)
        {
            annualPayment = NamingRightsCalculator.CalculateAnnualPayment(CompetitionValues.Int(team, "reputacao"), cfg);
        }

        stadium!["image"] = TeamMetadataService.GetStadium(team).Image;
        stadium["naming_original_name"] = CompetitionValues.Text(stadium, "nome");
        stadium["nome"] = "Arena " + CompetitionValues.Text(message, "naming_brand");
        stadium["naming_until"] = year + years - 1;
        stadium[AnnualPaymentKey] = annualPayment;

        PayMethod?.Invoke(null, [save, team, stadium, year]);
        StadiumService.NotifyChanged(CompetitionValues.Text(team, "id"));

        __result = new MessageService.ResponseResult(
            Changed: true,
            SuccessorPending: false,
            LocText.Of(
                "Naming rights concedido até {year}. Primeira parcela de {value} recebida.",
                ("year", (year + years - 1).ToString()),
                ("value", LocText.Money(annualPayment))));
        return false;
    }

    [HarmonyPatch("Pay")]
    [HarmonyPrefix]
    private static bool Pay_Prefix(
        Dictionary<string, Variant> save,
        Godot.Collections.Dictionary<string, Variant> team,
        Godot.Collections.Dictionary<string, Variant> stadium,
        int year)
    {
        if (!NamingRightsFeature.IsActive || save == null || team == null || stadium == null)
        {
            return true;
        }

        if (CompetitionValues.Int(stadium, "naming_paid_year") >= year)
        {
            return false;
        }

        long amount = ReadLong(stadium, AnnualPaymentKey, NamingRightsCalculator.VanillaAnnualPayment);
        if (amount <= 0)
        {
            amount = NamingRightsCalculator.VanillaAnnualPayment;
        }

        stadium["naming_paid_year"] = year;
        string arenaName = CompetitionValues.Text(stadium, "nome");

        FinanceService.Credit(
            save,
            team,
            amount,
            FinanceCategory.Sponsorship,
            LocText.Of("Naming rights: {arena} ({year})", ("arena", arenaName), ("year", year.ToString())));

        NotifyMethod?.Invoke(null,
        [
            save,
            team,
            "stadium_naming_payment",
            year,
            new Dictionary<string, Variant>
            {
                ["arena"] = arenaName,
                ["year"] = year.ToString(),
                ["annual_payment"] = LocText.Money(amount)
            }
        ]);

        return false;
    }

    [HarmonyPatch("UpdateContract")]
    [HarmonyPostfix]
    private static void UpdateContract_Postfix(Godot.Collections.Dictionary<string, Variant> stadium, bool __result)
    {
        if (!NamingRightsFeature.IsActive || stadium == null || __result)
        {
            return;
        }

        if (stadium.ContainsKey(AnnualPaymentKey) && CompetitionValues.Int(stadium, "naming_until") == 0)
        {
            stadium.Remove(AnnualPaymentKey);
        }
    }

    private static bool IsTeamManaged(Dictionary<string, Variant> save, string teamId)
    {
        if (IsManagedMethod != null && IsManagedMethod.Invoke(null, [save, teamId]) is bool managed)
        {
            return managed;
        }

        return CompetitionValues.Text(save, "player_team_id") == teamId || HumanCoachService.IsHumanTeam(save, teamId);
    }

    private static long ReadLong(Godot.Collections.Dictionary<string, Variant> dict, string key, long fallback)
        => dict.TryGetValue(key, out Variant val) ? val.AsInt64() : fallback;
}
