using System;
using System.Collections.Generic;
using GoFootLoader.Api;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Core;

namespace GoFootPatrocinios.Features.JobChangeSponsorReset;

public sealed class JobChangeSponsorResetFeature : ISponsorFeature
{
    public const string FeatureId = "JobChangeSponsorReset";

    internal static bool IsActive { get; private set; }

    public string Id => FeatureId;
    public string DisplayName => "Reset de Patrocinador IA ao Trocar de Clube";
    public bool IsEnabled(PatrociniosConfig config) => config.JobChangeSponsorReset.Enabled;
    public IReadOnlyList<Type> PatchTypes { get; } = [typeof(JobChangeSponsorPatches)];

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
