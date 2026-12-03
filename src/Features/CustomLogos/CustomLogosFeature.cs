using System;
using System.Collections.Generic;
using GoFootLoader.Api;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Core;

namespace GoFootPatrocinios.Features.CustomLogos;

public sealed class CustomLogosFeature : ISponsorFeature
{
    public const string FeatureId = "CustomLogos";

    internal static bool IsActive { get; private set; }
    internal static LogoResolver Resolver { get; } = new();
    internal static LogoTextureCache Cache { get; } = new();

    public string Id => FeatureId;
    public string DisplayName => "Logos Customizadas em Disco";
    public bool IsEnabled(PatrociniosConfig config) => config.CustomLogos.Enabled;
    public IReadOnlyList<Type> PatchTypes { get; } = [typeof(TeamShirtLogoPatches)];

    public void OnInitialize(IModContext ctx, PatrociniosConfig config)
    {
        Resolver.Configure(config.CustomLogos.LogosFolderName, ctx.ConfigDirectory, ctx.ModDirectory);
        Resolver.EnsureUserLogoDirectoryExists(ModLogger.Warn);
    }

    public void OnPatchesApplied(IModContext ctx, PatrociniosConfig config)
    {
        IsActive = true;
    }

    public void OnSessionModeChanged(IModContext ctx, bool onlineOrRemote)
    {
        IsActive = !onlineOrRemote;
        Cache.Clear();
        TeamShirtService.InvalidateCaches();
    }

    public void OnUnload()
    {
        IsActive = false;
        Cache.Clear();
        PatrociniosMod.Ctx?.RunOnMainThread(TeamShirtService.InvalidateCaches);
    }
}
