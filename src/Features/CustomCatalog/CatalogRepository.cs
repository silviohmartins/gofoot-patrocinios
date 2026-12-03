using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using GoFootPatrocinios.Config;

namespace GoFootPatrocinios.Features.CustomCatalog;

/// <summary>
/// Carrega, mescla e mantém o catálogo customizado de marcas e overrides em memória (puro .NET).
/// Ordem de prioridade (último vence):
/// 1. Marcas curadas embutidas do mod (se IncludeBuiltInBrands == true)
/// 2. Correções de progressão vanilla (se FixVanillaProgressionStagnation == true)
/// 3. Arquivo externo em ModDirectory (se existir)
/// 4. Arquivo externo em ConfigDirectory (maior prioridade — edições do usuário)
/// </summary>
public sealed class CatalogRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly Dictionary<string, CatalogBrandDefinition> _customBrands = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CatalogBrandOverride> _overrides = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, CatalogBrandDefinition> CustomBrands => _customBrands;
    public IReadOnlyDictionary<string, CatalogBrandOverride> Overrides => _overrides;

    public void Load(CustomCatalogConfig config, string? modDirectory, string? configDirectory, Action<string>? onWarn = null)
    {
        _customBrands.Clear();
        _overrides.Clear();

        if (config.IncludeBuiltInBrands)
        {
            foreach (CatalogBrandDefinition brand in CatalogBrandDefinition.CreateBuiltInBrands())
            {
                AddOrReplaceBrand(brand);
            }
        }

        if (config.FixVanillaProgressionStagnation)
        {
            foreach (CatalogBrandOverride ov in CatalogBrandOverride.CreateVanillaProgressionFixes())
            {
                MergeOverride(ov);
            }
        }

        string fileName = string.IsNullOrWhiteSpace(config.ExternalBrandsFile)
            ? "brands.json"
            : config.ExternalBrandsFile.Trim();

        if (!string.IsNullOrWhiteSpace(modDirectory))
        {
            string modBrandsPath = Path.Combine(modDirectory, fileName);
            if (File.Exists(modBrandsPath))
            {
                LoadExternalFile(modBrandsPath, onWarn);
            }
        }

        if (!string.IsNullOrWhiteSpace(configDirectory))
        {
            string userBrandsPath = Path.Combine(configDirectory, fileName);
            if (!File.Exists(userBrandsPath))
            {
                WriteTemplateFile(userBrandsPath, onWarn);
            }
            else
            {
                LoadExternalFile(userBrandsPath, onWarn);
            }
        }

        ApplyOverridesToCustomBrands();
    }

    public bool TryGetCustomBrand(string sponsorId, out CatalogBrandDefinition brand)
        => _customBrands.TryGetValue(sponsorId, out brand!);

    public bool TryGetOverride(string sponsorId, out CatalogBrandOverride brandOverride)
        => _overrides.TryGetValue(sponsorId, out brandOverride!);

    public IEnumerable<CatalogBrandDefinition> GetEnabledCustomBrands()
        => _customBrands.Values.Where(b => b.Enabled);

    private void LoadExternalFile(string path, Action<string>? onWarn)
    {
        try
        {
            string json = File.ReadAllText(path);
            ExternalBrandsFileModel? model = JsonSerializer.Deserialize<ExternalBrandsFileModel>(json, JsonOptions);
            if (model == null)
            {
                return;
            }

            if (model.Brands != null)
            {
                foreach (CatalogBrandDefinition brand in model.Brands)
                {
                    if (brand == null || string.IsNullOrWhiteSpace(brand.Id))
                    {
                        onWarn?.Invoke($"Marca sem 'id' ignorada em {Path.GetFileName(path)}.");
                        continue;
                    }
                    AddOrReplaceBrand(brand);
                }
            }

            if (model.Overrides != null)
            {
                foreach (CatalogBrandOverride ov in model.Overrides)
                {
                    if (ov == null || string.IsNullOrWhiteSpace(ov.Id))
                    {
                        onWarn?.Invoke($"Override sem 'id' ignorado em {Path.GetFileName(path)}.");
                        continue;
                    }
                    MergeOverride(ov);
                }
            }
        }
        catch (Exception ex)
        {
            onWarn?.Invoke($"Falha ao ler catálogo externo '{path}': {ex.Message}");
        }
    }

    private void AddOrReplaceBrand(CatalogBrandDefinition brand)
    {
        CatalogBrandDefinition normalized = brand.Normalize();
        if (!string.IsNullOrWhiteSpace(normalized.Id))
        {
            _customBrands[normalized.Id] = normalized;
        }
    }

    private void MergeOverride(CatalogBrandOverride incoming)
    {
        string id = incoming.Id.Trim();
        if (string.IsNullOrEmpty(id))
        {
            return;
        }

        if (!_overrides.TryGetValue(id, out CatalogBrandOverride? existing))
        {
            _overrides[id] = new CatalogBrandOverride
            {
                Id = id,
                Name = incoming.Name,
                Type = incoming.Type,
                MinReputation = incoming.MinReputation,
                MaxReputation = incoming.MaxReputation,
                Value = incoming.Value,
                ProgressionValues = incoming.ProgressionValues != null ? (long[])incoming.ProgressionValues.Clone() : null,
                Description = incoming.Description,
                MarcaReal = incoming.MarcaReal,
                Link = incoming.Link,
                Enabled = incoming.Enabled
            };
            return;
        }

        if (incoming.Name != null) existing.Name = incoming.Name;
        if (incoming.Type.HasValue) existing.Type = incoming.Type;
        if (incoming.MinReputation.HasValue) existing.MinReputation = incoming.MinReputation;
        if (incoming.MaxReputation.HasValue) existing.MaxReputation = incoming.MaxReputation;
        if (incoming.Value.HasValue) existing.Value = incoming.Value;
        if (incoming.ProgressionValues != null) existing.ProgressionValues = (long[])incoming.ProgressionValues.Clone();
        if (incoming.Description != null) existing.Description = incoming.Description;
        if (incoming.MarcaReal.HasValue) existing.MarcaReal = incoming.MarcaReal;
        if (incoming.Link != null) existing.Link = incoming.Link;
        if (incoming.Enabled.HasValue) existing.Enabled = incoming.Enabled;
    }

    private void ApplyOverridesToCustomBrands()
    {
        foreach (var (id, ov) in _overrides)
        {
            if (!_customBrands.TryGetValue(id, out CatalogBrandDefinition? brand))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(ov.Name)) brand.Name = ov.Name.Trim();
            if (ov.Type.HasValue) brand.Type = Math.Clamp(ov.Type.Value, 1, 3);
            if (ov.MinReputation.HasValue) brand.MinReputation = Math.Clamp(ov.MinReputation.Value, 0, 100);
            if (ov.MaxReputation.HasValue) brand.MaxReputation = Math.Clamp(ov.MaxReputation.Value, brand.MinReputation, 100);
            if (ov.Value.HasValue && ov.Value.Value > 0) brand.Value = ov.Value.Value;
            if (ov.ProgressionValues != null && ov.ProgressionValues.Length > 0) brand.ProgressionValues = ov.ProgressionValues;
            if (ov.Description != null) brand.Description = ov.Description.Trim();
            if (ov.MarcaReal.HasValue) brand.MarcaReal = ov.MarcaReal.Value;
            if (ov.Link != null) brand.Link = ov.Link.Trim();
            if (ov.Enabled.HasValue) brand.Enabled = ov.Enabled.Value;

            _customBrands[id] = brand.Normalize();
        }
    }

    private static void WriteTemplateFile(string path, Action<string>? onWarn)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            const string template = """
                {
                  // Adicione novas marcas em "brands" ou edite/desative marcas existentes (vanilla ou do mod) em "overrides".
                  // Coloque logos correspondentes em config/logos/<id>.png (ou .webp/.jpg).
                  "brands": [],
                  "overrides": []
                }
                """;
            File.WriteAllText(path, template);
        }
        catch (Exception ex)
        {
            onWarn?.Invoke($"Não foi possível criar template '{path}': {ex.Message}");
        }
    }
}
