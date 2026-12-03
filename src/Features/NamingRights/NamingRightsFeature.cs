using System;
using System.Collections.Generic;
using GoFootLoader.Api;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Core;

namespace GoFootPatrocinios.Features.NamingRights;

public sealed class NamingRightsFeature : ISponsorFeature
{
    public const string FeatureId = "NamingRights";

    internal static bool IsActive { get; private set; }

    public string Id => FeatureId;
    public string DisplayName => "Naming Rights Dinâmico";
    public bool IsEnabled(PatrociniosConfig config) => config.NamingRights.Enabled;
    public IReadOnlyList<Type> PatchTypes { get; } = [typeof(NamingRightsPatches)];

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
