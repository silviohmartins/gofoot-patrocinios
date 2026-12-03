using System;
using System.Collections.Generic;
using Godot;
using GoFootLoader.Api;
using GoFootPatrocinios.Config;
using HarmonyLib;

namespace GoFootPatrocinios.Features.JobChangeSponsorReset;

[HarmonyPatch(typeof(CoachJobMarketService), "CompleteAcceptance")]
internal static class JobChangeSponsorPatches
{
    [HarmonyPostfix]
    private static void CompleteAcceptance_Postfix(
        Dictionary<string, Variant> saveData,
        Godot.Collections.Dictionary<string, Variant> offer)
    {
        if (!JobChangeSponsorResetFeature.IsActive || saveData == null || offer == null)
        {
            return;
        }

        string newTeamId = offer.TryGetValue("team_id", out Variant teamVal) ? teamVal.AsString() : string.Empty;
        if (string.IsNullOrWhiteSpace(newTeamId))
        {
            return;
        }

        if (!HumanCoachService.IsHumanTeam(saveData, newTeamId))
        {
            return;
        }

        string previousSponsorId = SponsorService.GetTeamSponsorId(saveData, newTeamId);
        SponsorService.ReleaseCpuSponsor(saveData, newTeamId);
        string afterSponsorId = SponsorService.GetTeamSponsorId(saveData, newTeamId);

        if (!string.IsNullOrEmpty(previousSponsorId) && string.IsNullOrEmpty(afterSponsorId))
        {
            ModLogger.Info($"[JobChangeSponsorReset] Patrocinador IA '{previousSponsorId}' liberado no novo clube '{newTeamId}'.");
            if (PatrociniosConfig.Current.JobChangeSponsorReset.NotifyOnReset)
            {
                PatrociniosMod.Ctx?.RunOnMainThread(() =>
                    PatrociniosMod.Ctx.ShowToast(
                        "Novo clube assumido: você poderá escolher um novo patrocinador.",
                        ToastKind.Success));
            }
        }
    }
}
