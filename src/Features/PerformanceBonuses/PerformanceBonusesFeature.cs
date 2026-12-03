using System;
using System.Collections.Generic;
using GoFootLoader.Api;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Core;

namespace GoFootPatrocinios.Features.PerformanceBonuses;

public sealed class PerformanceBonusesFeature : ISponsorFeature
{
    public const string FeatureId = "PerformanceBonuses";

    internal static bool IsActive { get; private set; }

    public string Id => FeatureId;
    public string DisplayName => "Bônus por Desempenho em Partidas";
    public bool IsEnabled(PatrociniosConfig config) => config.PerformanceBonuses.Enabled;
    public IReadOnlyList<Type> PatchTypes { get; } = [typeof(MatchBonusPatches)];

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
