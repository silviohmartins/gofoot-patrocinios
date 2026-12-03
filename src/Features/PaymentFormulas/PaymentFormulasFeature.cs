using System;
using System.Collections.Generic;
using GoFootLoader.Api;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Core;

namespace GoFootPatrocinios.Features.PaymentFormulas;

public sealed class PaymentFormulasFeature : ISponsorFeature
{
    public const string FeatureId = "PaymentFormulas";

    internal static bool IsActive { get; private set; }

    public string Id => FeatureId;
    public string DisplayName => "Fórmulas Rebalanceadas e UI Transparente";
    public bool IsEnabled(PatrociniosConfig config) => config.PaymentFormulas.Enabled;
    public IReadOnlyList<Type> PatchTypes { get; } = [typeof(PaymentFormulaPatches)];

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
