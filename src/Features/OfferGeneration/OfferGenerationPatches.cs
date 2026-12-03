using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GoFootPatrocinios.Config;
using HarmonyLib;

namespace GoFootPatrocinios.Features.OfferGeneration;

[HarmonyPatch(typeof(SponsorService), nameof(SponsorService.GetOffersForTeam))]
internal static class OfferGenerationServicePatch
{
    [HarmonyPrefix]
    private static bool GetOffersForTeam_Prefix(
        Dictionary<string, Variant> saveData,
        string teamId,
        ref List<Dictionary<string, Variant>> __result)
    {
        if (!OfferGenerationFeature.IsActive || saveData == null || string.IsNullOrEmpty(teamId))
        {
            return true;
        }

        Dictionary<string, Variant>? teamCopy = TeamService.GetTeamCopy(saveData, teamId);
        if (teamCopy == null)
        {
            __result = new List<Dictionary<string, Variant>>();
            return false;
        }

        List<Dictionary<string, Variant>> allSponsors = DatabaseService.Instance?.GetAllSponsors()
            ?? new List<Dictionary<string, Variant>>();

        if (allSponsors.Count == 0)
        {
            __result = new List<Dictionary<string, Variant>>();
            return false;
        }

        var byId = new Dictionary<string, Dictionary<string, Variant>>(StringComparer.Ordinal);
        var candidates = new List<OfferCandidate>(allSponsors.Count);

        foreach (Dictionary<string, Variant> sponsor in allSponsors)
        {
            string id = ReadString(sponsor, "id");
            if (string.IsNullOrEmpty(id) || !byId.TryAdd(id, sponsor))
            {
                continue;
            }

            candidates.Add(new OfferCandidate(
                Id: id,
                Type: Math.Clamp(ReadInt(sponsor, "type", 1), 1, 3),
                MinReputation: ReadInt(sponsor, "min_reputation", 0),
                MaxReputation: ReadInt(sponsor, "max_reputation", 100)));
        }

        Godot.Collections.Dictionary<string, Variant>? currentContract = SponsorService.GetTeamSponsorContract(saveData, teamId);
        string currentSponsorId = currentContract != null && currentContract.TryGetValue("sponsor_id", out Variant spVal)
            ? spVal.AsString()
            : string.Empty;
        int currentLevel = currentContract != null && currentContract.TryGetValue("level", out Variant lvVal)
            ? lvVal.AsInt32()
            : 0;

        // Se o patrocinador atual estiver desabilitado ou ausente de GetAllSponsors, busca via GetSponsorById para manter opção de renovação.
        if (!string.IsNullOrEmpty(currentSponsorId) && !byId.ContainsKey(currentSponsorId))
        {
            Dictionary<string, Variant>? currentDef = DatabaseService.Instance?.GetSponsorById(currentSponsorId);
            if (currentDef != null)
            {
                byId[currentSponsorId] = currentDef;
                candidates.Add(new OfferCandidate(
                    Id: currentSponsorId,
                    Type: Math.Clamp(ReadInt(currentDef, "type", 1), 1, 3),
                    MinReputation: ReadInt(currentDef, "min_reputation", 0),
                    MaxReputation: ReadInt(currentDef, "max_reputation", 100)));
            }
        }

        int reputation = ClubEconomy.RoundedReputation(teamCopy);
        List<SelectedOffer> selected = OfferSelector.SelectOffers(
            candidates,
            reputation,
            currentSponsorId,
            currentLevel,
            PatrociniosConfig.Current.OfferGeneration);

        var offers = new List<Dictionary<string, Variant>>(selected.Count);
        foreach (SelectedOffer pick in selected)
        {
            if (byId.TryGetValue(pick.Id, out Dictionary<string, Variant>? sponsorDef))
            {
                offers.Add(CloneSponsorForUi(sponsorDef, pick.OfferedLevel));
            }
        }

        __result = offers;
        return false;
    }

    private static Dictionary<string, Variant> CloneSponsorForUi(Dictionary<string, Variant> sponsor, int offeredLevel)
    {
        var copy = sponsor.ToDictionary(kvp => kvp.Key, kvp => kvp.Value, StringComparer.Ordinal);
        int clampedLevel = Math.Clamp(offeredLevel, 1, 3);
        copy["offered_level"] = clampedLevel;
        copy["value"] = ResolveSponsorValue(copy, clampedLevel);
        return copy;
    }

    private static long ResolveSponsorValue(Dictionary<string, Variant> sponsor, int level)
    {
        if (sponsor.TryGetValue("progression_values", out Variant progVal) && progVal.VariantType == Variant.Type.Array)
        {
            Godot.Collections.Array arr = progVal.AsGodotArray();
            if (arr.Count > 0)
            {
                return arr[Math.Clamp(level - 1, 0, arr.Count - 1)].AsInt64();
            }
        }

        if (sponsor.TryGetValue("value", out Variant val))
        {
            return val.AsInt64();
        }

        return 0L;
    }

    private static string ReadString(Dictionary<string, Variant> dict, string key)
        => dict.TryGetValue(key, out Variant val) ? val.AsString() : string.Empty;

    private static int ReadInt(Dictionary<string, Variant> dict, string key, int fallback)
        => dict.TryGetValue(key, out Variant val) ? val.AsInt32() : fallback;
}

[HarmonyPatch(typeof(SponsorProposalModal), nameof(SponsorProposalModal.Initialize))]
internal static class SponsorProposalModalLayoutPatch
{
    private const string ScrollWrapperName = "ModOffersScrollWrapper";

    [HarmonyPostfix]
    private static void Initialize_Postfix(SponsorProposalModal __instance, List<Dictionary<string, Variant>> offers)
    {
        if (!OfferGenerationFeature.IsActive || __instance == null || offers == null || offers.Count <= 3)
        {
            return;
        }

        try
        {
            ModalShell? shell = __instance.GetNodeOrNull<ModalShell>("%ModalShell");
            HBoxContainer? offersContainer = __instance.GetNodeOrNull<HBoxContainer>("%OffersContainer");
            if (shell == null || offersContainer == null)
            {
                return;
            }

            float targetWidth = offers.Count == 4 ? 1140f : 1180f;
            float targetHeight = offers.Count > 4 ? 590f : 565f;
            shell.SetModalSize(new Vector2(targetWidth, targetHeight));

            foreach (Node child in offersContainer.GetChildren())
            {
                if (child is Control card)
                {
                    card.CustomMinimumSize = new Vector2(250f, card.CustomMinimumSize.Y);
                }
            }

            // Para 5+ ofertas, envolve OffersContainer em ScrollContainer horizontal para evitar corte na tela.
            if (offers.Count > 4 && offersContainer.GetParent() is Node parent && parent.Name != ScrollWrapperName)
            {
                int index = offersContainer.GetIndex();
                var scroll = new ScrollContainer
                {
                    Name = ScrollWrapperName,
                    HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
                    VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    SizeFlagsVertical = Control.SizeFlags.ExpandFill
                };

                parent.RemoveChild(offersContainer);
                parent.AddChild(scroll);
                parent.MoveChild(scroll, index);
                scroll.AddChild(offersContainer);
            }
        }
        catch (Exception ex)
        {
            ModLogger.Warn($"[OfferGeneration] Aviso ao ajustar layout do SponsorProposalModal: {ex.Message}");
        }
    }
}
