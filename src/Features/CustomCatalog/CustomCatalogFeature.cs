using System;
using System.Collections.Generic;
using GoFootLoader.Api;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Core;

namespace GoFootPatrocinios.Features.CustomCatalog;

public sealed class CustomCatalogFeature : ISponsorFeature
{
    public const string FeatureId = "CustomCatalog";

    internal static bool IsActive { get; private set; }
    internal static CatalogRepository Repository { get; } = new();

    public string Id => FeatureId;
    public string DisplayName => "Catálogo Customizado de Marcas";
    public bool IsEnabled(PatrociniosConfig config) => config.CustomCatalog.Enabled;
    public IReadOnlyList<Type> PatchTypes { get; } = [typeof(SponsorCatalogPatches)];

    public void OnInitialize(IModContext ctx, PatrociniosConfig config)
    {
        Repository.Load(config.CustomCatalog, ctx.ModDirectory, ctx.ConfigDirectory, ModLogger.Warn);
    }

    public void OnPatchesApplied(IModContext ctx, PatrociniosConfig config)
    {
        IsActive = true;
        ModLogger.Info(
            $"[{FeatureId}] Carregadas {Repository.CustomBrands.Count} marca(s) customizada(s) e " +
            $"{Repository.Overrides.Count} override(s).");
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
