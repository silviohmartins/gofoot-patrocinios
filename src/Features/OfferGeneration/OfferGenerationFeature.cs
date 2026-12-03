using System;
using System.Collections.Generic;
using GoFootLoader.Api;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Core;

namespace GoFootPatrocinios.Features.OfferGeneration;

public sealed class OfferGenerationFeature : ISponsorFeature
{
    public const string FeatureId = "OfferGeneration";

    internal static bool IsActive { get; private set; }

    public string Id => FeatureId;
    public string DisplayName => "Ofertas Configuráveis e Variedade";
    public bool IsEnabled(PatrociniosConfig config) => config.OfferGeneration.Enabled;
    public IReadOnlyList<Type> PatchTypes { get; } =
    [
        typeof(OfferGenerationServicePatch),
        typeof(SponsorProposalModalLayoutPatch)
    ];

    public void OnPatchesApplied(IModContext ctx, PatrociniosConfig config)
    {
        IsActive = true;
    }

    public void OnSessionModeChanged(IModContext ctx, bool onlineOrRemote)
    {
        IsActive = !onlineOrRemote;
    }

    public void OnUnload()
    {
        IsActive = false;
    }
}
