using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GoFootLoader.Api;
using GoFootPatrocinios.Config;
using HarmonyLib;

namespace GoFootPatrocinios.Core;

public enum FeatureStatus
{
    DisabledByConfig,
    Active,
    Failed
}

public sealed record FeatureLoadReport(
    string Id,
    string DisplayName,
    FeatureStatus Status,
    int PatchedMethodCount,
    string? ErrorMessage = null);

/// <summary>
/// Orquestra o ciclo de vida das features modulares com isolamento total de falhas:
/// - Features desativadas na config não aplicam nenhum patch Harmony.
/// - Se uma feature falhar (ex.: mudança de assinatura em update do jogo), apenas os patches
///   daquela feature são revertidos e as demais continuam operando normalmente.
/// </summary>
public sealed class FeatureRegistry
{
    private readonly List<ISponsorFeature> _registeredFeatures;
    private readonly List<ISponsorFeature> _activeFeatures = new();
    private readonly List<FeatureLoadReport> _reports = new();

    public FeatureRegistry(IEnumerable<ISponsorFeature> features)
    {
        _registeredFeatures = features.ToList();
    }

    public IReadOnlyList<ISponsorFeature> ActiveFeatures => _activeFeatures;
    public IReadOnlyList<FeatureLoadReport> Reports => _reports;

    public bool IsFeatureActive(string featureId)
        => _activeFeatures.Any(f => string.Equals(f.Id, featureId, StringComparison.OrdinalIgnoreCase));

    public void LoadAll(IModContext ctx, PatrociniosConfig config)
    {
        _activeFeatures.Clear();
        _reports.Clear();

        foreach (ISponsorFeature feature in _registeredFeatures)
        {
            if (!feature.IsEnabled(config))
            {
                ModLogger.Info($"[{feature.Id}] Desativada em patrocinios.json (nenhum patch aplicado).");
                _reports.Add(new FeatureLoadReport(feature.Id, feature.DisplayName, FeatureStatus.DisabledByConfig, 0));
                continue;
            }

            var appliedMethods = new List<MethodInfo>();
            try
            {
                feature.OnInitialize(ctx, config);

                foreach (Type patchType in feature.PatchTypes)
                {
                    List<MethodInfo> patched = ctx.Harmony.CreateClassProcessor(patchType).Patch();
                    if (patched != null)
                    {
                        appliedMethods.AddRange(patched);
                    }
                }

                feature.OnPatchesApplied(ctx, config);
                _activeFeatures.Add(feature);

                int distinctCount = appliedMethods.Distinct().Count();
                ModLogger.Info($"[{feature.Id}] Ativa ({feature.DisplayName}) — {distinctCount} método(s) hookado(s).");
                _reports.Add(new FeatureLoadReport(feature.Id, feature.DisplayName, FeatureStatus.Active, distinctCount));
            }
            catch (Exception ex)
            {
                RollbackFeaturePatches(ctx.Harmony, feature, appliedMethods);
                SafeCall(() => feature.OnUnload(), feature.Id, nameof(ISponsorFeature.OnUnload));

                ModLogger.Error($"[{feature.Id}] Falha ao carregar feature (isolada para não afetar o restante do mod): {ex.Message}", ex);
                _reports.Add(new FeatureLoadReport(feature.Id, feature.DisplayName, FeatureStatus.Failed, 0, ex.Message));
            }
        }
    }

    public void NotifyGameReady(IModContext ctx, GameManager gameManager)
    {
        foreach (ISponsorFeature feature in _activeFeatures)
        {
            SafeCall(() => feature.OnGameReady(ctx, gameManager), feature.Id, nameof(ISponsorFeature.OnGameReady));
        }
    }

    public void NotifySessionModeChanged(IModContext ctx, bool onlineOrRemote)
    {
        foreach (ISponsorFeature feature in _activeFeatures)
        {
            SafeCall(() => feature.OnSessionModeChanged(ctx, onlineOrRemote), feature.Id, nameof(ISponsorFeature.OnSessionModeChanged));
        }
    }

    public void UnloadAll()
    {
        for (int i = _activeFeatures.Count - 1; i >= 0; i--)
        {
            ISponsorFeature feature = _activeFeatures[i];
            SafeCall(() => feature.OnUnload(), feature.Id, nameof(ISponsorFeature.OnUnload));
        }
        _activeFeatures.Clear();
    }

    private static void RollbackFeaturePatches(Harmony harmony, ISponsorFeature feature, List<MethodInfo> appliedMethods)
    {
        if (appliedMethods.Count == 0)
        {
            return;
        }

        var patchTypeSet = new HashSet<Type>(feature.PatchTypes);
        foreach (MethodInfo original in appliedMethods.Distinct())
        {
            try
            {
                Patches? info = Harmony.GetPatchInfo(original);
                if (info == null)
                {
                    continue;
                }

                IEnumerable<Patch> owned = info.Prefixes
                    .Concat(info.Postfixes)
                    .Concat(info.Transpilers)
                    .Concat(info.Finalizers)
                    .Where(p => string.Equals(p.owner, harmony.Id, StringComparison.Ordinal)
                                && p.PatchMethod?.DeclaringType != null
                                && patchTypeSet.Contains(p.PatchMethod.DeclaringType));

                foreach (Patch patch in owned.ToList())
                {
                    harmony.Unpatch(original, patch.PatchMethod);
                }
            }
            catch (Exception rollbackEx)
            {
                ModLogger.Warn($"[{feature.Id}] Aviso ao reverter patch de {original.Name}: {rollbackEx.Message}");
            }
        }
    }

    private static void SafeCall(Action action, string featureId, string phase)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            ModLogger.Error($"[{featureId}] Erro em {phase}: {ex.Message}", ex);
        }
    }
}
