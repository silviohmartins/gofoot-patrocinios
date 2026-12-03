using System;
using System.Collections.Generic;
using GoFootLoader.Api;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Core;

namespace GoFootPatrocinios.Features.MultiSlotSponsors;

public sealed class MultiSlotSponsorsFeature : ISponsorFeature
{
    public const string FeatureId = "MultiSlotSponsors";

    internal static bool IsActive { get; private set; }

    public string Id => FeatureId;
    public string DisplayName => "Múltiplos Slots de Patrocínio";
    public bool IsEnabled(PatrociniosConfig config) => config.MultiSlotSponsors.Enabled;
    public IReadOnlyList<Type> PatchTypes { get; } =
    [
        typeof(MultiSlotMonthlyRetainerPatch),
        typeof(MultiSlotMatchPaymentPatch),
        typeof(MultiSlotCashbackPatch),
        typeof(MultiSlotUiPatches)
    ];

    public void OnPatchesApplied(IModContext ctx, PatrociniosConfig config)
    {
        IsActive = true;
    }

    public void OnGameReady(IModContext ctx, GameManager gameManager)
    {
        MultiSlotUiPatches.RefreshOpenModals();
    }

    public void OnSessionModeChanged(IModContext ctx, bool onlineOrRemote)
    {
        IsActive = !onlineOrRemote;
        if (onlineOrRemote)
        {
            MultiSlotUiPatches.RemoveInjectedControls();
        }
        else
        {
            MultiSlotUiPatches.RefreshOpenModals();
        }
    }

    public void OnUnload()
    {
        IsActive = false;
        PatrociniosMod.Ctx?.RunOnMainThread(MultiSlotUiPatches.RemoveInjectedControls);
    }
}
