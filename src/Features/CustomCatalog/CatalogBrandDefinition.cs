using System;
using System.Collections.Generic;

namespace GoFootPatrocinios.Features.CustomCatalog;

/// <summary>
/// Definição de uma marca customizada (pura em .NET, sem dependência de Godot).
/// </summary>
public sealed class CatalogBrandDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Type { get; set; } = 1;
    public int MinReputation { get; set; } = 0;
    public int MaxReputation { get; set; } = 100;
    public long Value { get; set; }
    public long[] ProgressionValues { get; set; } = Array.Empty<long>();
    public string Description { get; set; } = string.Empty;
    public bool MarcaReal { get; set; }
    public string Link { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Cor de destaque opcional (#RRGGBB) usada pelo módulo CustomLogos caso não haja arquivo de logo em disco.
    /// </summary>
    public string? AccentColorHex { get; set; }

    public CatalogBrandDefinition Normalize()
    {
        int clampedType = Math.Clamp(Type, 1, 3);
        int minRep = Math.Clamp(MinReputation, 0, 100);
        int maxRep = Math.Clamp(MaxReputation, minRep, 100);

        long[] prog;
        if (ProgressionValues != null && ProgressionValues.Length >= 3)
        {
            prog =
            [
                Math.Max(1L, ProgressionValues[0]),
                Math.Max(1L, ProgressionValues[1]),
                Math.Max(1L, ProgressionValues[2])
            ];
        }
        else if (ProgressionValues != null && ProgressionValues.Length > 0)
        {
            long p0 = Math.Max(1L, ProgressionValues[0]);
            long p1 = ProgressionValues.Length > 1 ? Math.Max(1L, ProgressionValues[1]) : p0;
            long p2 = ProgressionValues.Length > 2 ? Math.Max(1L, ProgressionValues[2]) : p1;
            prog = [p0, p1, p2];
        }
        else
        {
            long baseVal = Math.Max(1L, Value);
            prog = [baseVal, baseVal, baseVal];
        }

        long baseValue = Value > 0 ? Value : prog[0];

        return new CatalogBrandDefinition
        {
            Id = Id.Trim(),
            Name = string.IsNullOrWhiteSpace(Name) ? Id.Trim() : Name.Trim(),
            Type = clampedType,
            MinReputation = minRep,
            MaxReputation = maxRep,
            Value = baseValue,
            ProgressionValues = prog,
            Description = Description?.Trim() ?? string.Empty,
            MarcaReal = MarcaReal,
            Link = Link?.Trim() ?? string.Empty,
            Enabled = Enabled,
            AccentColorHex = string.IsNullOrWhiteSpace(AccentColorHex) ? null : AccentColorHex.Trim()
        };
    }

    public static List<CatalogBrandDefinition> CreateBuiltInBrands() =>
    [
        new CatalogBrandDefinition
        {
            Id = "vortex_energy",
            Name = "Vortex Energy",
            Type = 1,
            MinReputation = 65,
            MaxReputation = 100,
            Value = 95_000L,
            ProgressionValues = [95_000L, 115_000L, 140_000L],
            Description = "Bebida energética global com foco em clubes de elite e receita previsível por partida.",
            AccentColorHex = "#00C853"
        },
        new CatalogBrandDefinition
        {
            Id = "banco_aura",
            Name = "Banco Aura",
            Type = 3,
            MinReputation = 60,
            MaxReputation = 100,
            Value = 5L,
            ProgressionValues = [5L, 6L, 8L],
            Description = "Instituição financeira parceira de grandes investimentos no mercado de transferências.",
            AccentColorHex = "#FFB300"
        },
        new CatalogBrandDefinition
        {
            Id = "kronos_bet",
            Name = "Kronos Bet",
            Type = 2,
            MinReputation = 50,
            MaxReputation = 90,
            Value = 9L,
            ProgressionValues = [9L, 11L, 13L],
            Description = "Casa de apostas esportivas voltada a clubes em ascensão com bom apelo de público.",
            AccentColorHex = "#7C4DFF"
        },
        new CatalogBrandDefinition
        {
            Id = "mercado_sul",
            Name = "Supermercado Sul",
            Type = 1,
            MinReputation = 0,
            MaxReputation = 45,
            Value = 32_000L,
            ProgressionValues = [32_000L, 40_000L, 50_000L],
            Description = "Rede regional tradicional que apoia clubes locais com pagamentos fixos por partida.",
            AccentColorHex = "#E53935"
        },
        new CatalogBrandDefinition
        {
            Id = "fintech_gol",
            Name = "GolPay",
            Type = 3,
            MinReputation = 0,
            MaxReputation = 55,
            Value = 3L,
            ProgressionValues = [3L, 4L, 5L],
            Description = "Carteira digital esportiva com retorno financeiro nas contratações do clube.",
            AccentColorHex = "#00ACC1"
        },
        new CatalogBrandDefinition
        {
            Id = "aero_wings",
            Name = "AeroWings",
            Type = 2,
            MinReputation = 80,
            MaxReputation = 100,
            Value = 14L,
            ProgressionValues = [14L, 17L, 20L],
            Description = "Companhia aérea internacional dedicada aos maiores estádios e torcidas do país.",
            AccentColorHex = "#1E88E5"
        }
    ];
}

/// <summary>
/// Permite editar parcialmente ou desabilitar marcas vanilla (ou embutidas) via brands.json.
/// </summary>
public sealed class CatalogBrandOverride
{
    public string Id { get; set; } = string.Empty;
    public string? Name { get; set; }
    public int? Type { get; set; }
    public int? MinReputation { get; set; }
    public int? MaxReputation { get; set; }
    public long? Value { get; set; }
    public long[]? ProgressionValues { get; set; }
    public string? Description { get; set; }
    public bool? MarcaReal { get; set; }
    public string? Link { get; set; }
    public bool? Enabled { get; set; }

    public static List<CatalogBrandOverride> CreateVanillaProgressionFixes() =>
    [
        // Vanilla: Skål tinha [80000, 80000, 80000] (sem progressão e muito forte em clubes pequenos).
        new CatalogBrandOverride
        {
            Id = "skal",
            Value = 65_000L,
            ProgressionValues = [65_000L, 78_000L, 92_000L]
        },
        // Vanilla: Pet shop AU tinha [3, 3, 4] (Nível 2 idêntico ao Nível 1).
        new CatalogBrandOverride
        {
            Id = "au",
            Value = 3L,
            ProgressionValues = [3L, 4L, 5L]
        }
    ];
}

public sealed class ExternalBrandsFileModel
{
    public List<CatalogBrandDefinition> Brands { get; set; } = new();
    public List<CatalogBrandOverride> Overrides { get; set; } = new();
}
