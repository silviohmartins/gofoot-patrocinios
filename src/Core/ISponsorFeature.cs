using System;
using System.Collections.Generic;
using GoFootLoader.Api;
using GoFootPatrocinios.Config;

namespace GoFootPatrocinios.Core;

/// <summary>
/// Contrato de uma funcionalidade modular do mod de patrocínios.
/// Cada item do mapa de hooks (seção 9.2) implementa esta interface de forma independente,
/// permitindo desativação via config.json ou remoção permanente sem acoplamento com os demais módulos.
/// </summary>
public interface ISponsorFeature
{
    /// <summary>Identificador estável da feature (ex.: "CustomCatalog").</summary>
    string Id { get; }

    /// <summary>Nome legível para logs.</summary>
    string DisplayName { get; }

    /// <summary>Indica se a feature está habilitada na configuração atual.</summary>
    bool IsEnabled(PatrociniosConfig config);

    /// <summary>Classes anotadas com [HarmonyPatch] pertencentes exclusivamente a esta feature.</summary>
    IReadOnlyList<Type> PatchTypes { get; }

    /// <summary>Inicialização antes de aplicar os patches Harmony da feature.</summary>
    void OnInitialize(IModContext ctx, PatrociniosConfig config) { }

    /// <summary>Executado logo após os patches Harmony desta feature serem aplicados com sucesso.</summary>
    void OnPatchesApplied(IModContext ctx, PatrociniosConfig config) { }

    /// <summary>Executado na thread principal quando GameManager._Ready concluir.</summary>
    void OnGameReady(IModContext ctx, GameManager gameManager) { }

    /// <summary>Executado na thread principal quando a sessão alterna entre offline e online/remota.</summary>
    void OnSessionModeChanged(IModContext ctx, bool onlineOrRemote) { }

    /// <summary>Limpeza de caches, nós de UI ou estado em memória ao descarregar o mod ou falhar o patch.</summary>
    void OnUnload() { }
}
