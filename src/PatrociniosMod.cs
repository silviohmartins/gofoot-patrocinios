using System.Linq;
using GoFootLoader.Api;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Core;
using GoFootPatrocinios.Features.ContractManagement;
using GoFootPatrocinios.Features.CustomCatalog;
using GoFootPatrocinios.Features.CustomLogos;
using GoFootPatrocinios.Features.JobChangeSponsorReset;
using GoFootPatrocinios.Features.MultiSlotSponsors;
using GoFootPatrocinios.Features.NamingRights;
using GoFootPatrocinios.Features.OfferGeneration;
using GoFootPatrocinios.Features.PaymentFormulas;
using GoFootPatrocinios.Features.PerformanceBonuses;

namespace GoFootPatrocinios;

public sealed class PatrociniosMod : IGoFootMod
{
    internal static IModContext Ctx { get; private set; } = null!;
    internal static FeatureRegistry Registry { get; private set; } = null!;

    public void OnLoad(IModContext ctx)
    {
        Ctx = ctx;
        ModLogger.Attach(ctx.Log);

        PatrociniosConfig.Load(ctx.ConfigDirectory, ModLogger.Warn);

        // Registro central de features (cada item da seção 9.2 é um módulo independente).
        // Para remover permanentemente uma funcionalidade após o lançamento oficial do jogo,
        // basta apagar a pasta em src/Features/<Modulo> e remover a respectiva linha abaixo.
        Registry = new FeatureRegistry(
        [
            new CustomCatalogFeature(),
            new CustomLogosFeature(),
            new PaymentFormulasFeature(),
            new PerformanceBonusesFeature(),
            new OfferGenerationFeature(),
            new MultiSlotSponsorsFeature(),
            new ContractManagementFeature(),
            new NamingRightsFeature(),
            new JobChangeSponsorResetFeature(),
        ]);

        Registry.LoadAll(ctx, PatrociniosConfig.Current);

        int activeCount = Registry.ActiveFeatures.Count;
        int totalCount = Registry.Reports.Count;
        int patchCount = ctx.Harmony.GetPatchedMethods().Count();
        ctx.Log.Info(
            $"Patrocínios Expandidos v{ctx.Manifest.Version} carregado (jogo {ctx.GameVersion}, " +
            $"{activeCount}/{totalCount} feature(s) ativa(s), {patchCount} método(s) hookado(s)).");
    }

    public void OnGameReady(IModContext ctx, GameManager gameManager)
    {
        if (ctx.CanRunInCurrentSession())
        {
            ctx.RunOnMainThread(() => Registry.NotifyGameReady(ctx, gameManager));
        }
    }

    public void OnSessionModeChanged(IModContext ctx, bool onlineOrRemote)
    {
        ctx.RunOnMainThread(() => Registry.NotifySessionModeChanged(ctx, onlineOrRemote));
    }

    public void OnUnload()
    {
        // Sem PatrociniosConfig.Save aqui para não sobrescrever edições manuais do usuário em disco.
        Registry?.UnloadAll();
        Ctx?.Harmony.UnpatchAll(Ctx.Harmony.Id);
    }
}
