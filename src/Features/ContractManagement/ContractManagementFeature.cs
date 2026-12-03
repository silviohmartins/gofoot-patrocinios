using System;
using System.Collections.Generic;
using GoFootLoader.Api;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Core;

namespace GoFootPatrocinios.Features.ContractManagement;

public sealed class ContractManagementFeature : ISponsorFeature
{
    public const string FeatureId = "ContractManagement";

    internal static bool IsActive { get; private set; }

    public string Id => FeatureId;
    public string DisplayName => "Gestão de Contrato (Renovação e Rescisão)";
    public bool IsEnabled(PatrociniosConfig config) => config.ContractManagement.Enabled;
    public IReadOnlyList<Type> PatchTypes { get; } =
    [
        typeof(SuggestRenewalValueSafetyPatch),
        typeof(SponsorInfoModalContractPatches)
    ];

    public void OnPatchesApplied(IModContext ctx, PatrociniosConfig config)
    {
        IsActive = true;
    }

    public void OnGameReady(IModContext ctx, GameManager gameManager)
    {
        SponsorInfoModalContractPatches.RefreshOpenModals();
    }

    public void OnSessionModeChanged(IModContext ctx, bool onlineOrRemote)
    {
        IsActive = !onlineOrRemote;
        if (onlineOrRemote)
        {
            SponsorInfoModalContractPatches.RemoveInjectedControls();
        }
        else
        {
            SponsorInfoModalContractPatches.RefreshOpenModals();
        }
    }

    public void OnUnload()
    {
        IsActive = false;
        PatrociniosMod.Ctx?.RunOnMainThread(SponsorInfoModalContractPatches.RemoveInjectedControls);
    }
}
