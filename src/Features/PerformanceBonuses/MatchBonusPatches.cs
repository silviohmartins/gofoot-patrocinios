using System.Collections.Generic;
using Godot;
using GoFootPatrocinios.Config;
using HarmonyLib;

namespace GoFootPatrocinios.Features.PerformanceBonuses;

[HarmonyPatch(typeof(MatchFinanceService), nameof(MatchFinanceService.Apply))]
internal static class MatchBonusPatches
{
    [HarmonyPostfix]
    private static void Apply_Postfix(
        Dictionary<string, Variant> saveData,
        IEnumerable<MatchEngine.LiveMatch> liveMatches)
    {
        if (!PerformanceBonusesFeature.IsActive || saveData == null || liveMatches == null)
        {
            return;
        }

        PerformanceBonusesConfig cfg = PatrociniosConfig.Current.PerformanceBonuses;
        if (cfg.WinBonusPercentOfMonthly <= 0 &&
            cfg.CleanSheetBonusPercentOfMonthly <= 0 &&
            cfg.AwayWinExtraPercentOfMonthly <= 0)
        {
            return;
        }

        SponsorService.SponsorIndex sponsorIndex = SponsorService.BuildIndex(saveData);
        TeamService.TeamIndex teamIndex = TeamService.BuildIndex(saveData);

        foreach (MatchEngine.LiveMatch match in liveMatches)
        {
            if (match == null || match.Friendly)
            {
                continue;
            }

            TryPayTeamBonus(
                saveData, sponsorIndex, teamIndex,
                match.HomeTeamId, match.HomeScore, match.AwayScore,
                isAway: false, match.NeutralVenue, cfg);

            TryPayTeamBonus(
                saveData, sponsorIndex, teamIndex,
                match.AwayTeamId, match.AwayScore, match.HomeScore,
                isAway: true, match.NeutralVenue, cfg);
        }
    }

    private static void TryPayTeamBonus(
        Dictionary<string, Variant> saveData,
        SponsorService.SponsorIndex sponsorIndex,
        TeamService.TeamIndex teamIndex,
        string teamId,
        int goalsFor,
        int goalsAgainst,
        bool isAway,
        bool isNeutralVenue,
        PerformanceBonusesConfig cfg)
    {
        if (string.IsNullOrEmpty(teamId))
        {
            return;
        }

        if (!cfg.ApplyToNpcClubs && !HumanCoachService.IsHumanTeam(saveData, teamId))
        {
            return;
        }

        if (!sponsorIndex.TryGet(teamId, out Godot.Collections.Dictionary<string, Variant> mapping))
        {
            return;
        }

        if (!teamIndex.TryGet(teamId, out Godot.Collections.Dictionary<string, Variant> team))
        {
            return;
        }

        int sponsorType = mapping.TryGetValue("type", out Variant typeVal) ? typeVal.AsInt32() : 1;
        long sponsorValue = mapping.TryGetValue("value", out Variant valVal) ? valVal.AsInt64() : 0L;
        int rep = ClubEconomy.RoundedReputation(team);

        long monthlyRetainer = SponsorService.CalculateMonthlyRetainer(sponsorType, sponsorValue, rep);
        MatchBonusBreakdown breakdown = PerformanceBonusCalculator.CalculateMatchBonus(
            monthlyRetainer, goalsFor, goalsAgainst, isAway, isNeutralVenue, cfg);

        if (breakdown.Total <= 0)
        {
            return;
        }

        string reason = breakdown.BuildReason();
        if (!FinanceService.Credit(saveData, team, breakdown.Total, FinanceCategory.Sponsorship, LocText.Of(reason)))
        {
            return;
        }

        long seasonEarned = mapping.TryGetValue("season_earned", out Variant seVal) ? seVal.AsInt64() : 0L;
        long totalEarned = mapping.TryGetValue("total_earned", out Variant teVal) ? teVal.AsInt64() : 0L;
        mapping["season_earned"] = seasonEarned + breakdown.Total;
        mapping["total_earned"] = totalEarned + breakdown.Total;
    }
}
