using System;
using System.IO;
using System.Linq;
using GoFootPatrocinios.Config;
using GoFootPatrocinios.Features.CustomCatalog;
using Xunit;

namespace GoFootPatrocinios.Tests;

public sealed class CustomCatalogTests : IDisposable
{
    private readonly string _tempDir;

    public CustomCatalogTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "gofoot-patrocinios-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void Load_WithDefaults_ProvidesBuiltInBrandsAndVanillaFixes()
    {
        var repo = new CatalogRepository();
        var cfg = new CustomCatalogConfig
        {
            IncludeBuiltInBrands = true,
            FixVanillaProgressionStagnation = true
        };

        repo.Load(cfg, modDirectory: null, configDirectory: _tempDir);

        Assert.Equal(6, repo.CustomBrands.Count);
        Assert.True(repo.TryGetCustomBrand("vortex_energy", out CatalogBrandDefinition vortex));
        Assert.Equal(1, vortex.Type);
        Assert.Equal([95_000L, 115_000L, 140_000L], vortex.ProgressionValues);

        Assert.True(repo.TryGetOverride("skal", out CatalogBrandOverride skalFix));
        Assert.NotNull(skalFix.ProgressionValues);
        Assert.Equal([65_000L, 78_000L, 92_000L], skalFix.ProgressionValues!);

        Assert.True(File.Exists(Path.Combine(_tempDir, "brands.json")));
    }

    [Fact]
    public void Load_ExternalUserBrands_OverridesBuiltInAndSupportsDisabling()
    {
        string brandsPath = Path.Combine(_tempDir, "brands.json");
        File.WriteAllText(brandsPath, """
            {
              // Comentário permitido no JSON
              "brands": [
                {
                  "id": "minha_marca",
                  "name": "Minha Marca FC",
                  "type": 2,
                  "minReputation": 30,
                  "maxReputation": 85,
                  "progressionValues": [8, 10, 12],
                  "description": "Marca adicionada pelo usuário."
                }
              ],
              "overrides": [
                {
                  "id": "vortex_energy",
                  "enabled": false
                },
                {
                  "id": "BB",
                  "minReputation": 70
                }
              ]
            }
            """);

        var repo = new CatalogRepository();
        repo.Load(new CustomCatalogConfig(), modDirectory: null, configDirectory: _tempDir);

        Assert.True(repo.TryGetCustomBrand("minha_marca", out CatalogBrandDefinition added));
        Assert.Equal("Minha Marca FC", added.Name);
        Assert.Equal(8L, added.Value);

        Assert.True(repo.TryGetCustomBrand("vortex_energy", out CatalogBrandDefinition disabled));
        Assert.False(disabled.Enabled);
        Assert.DoesNotContain(repo.GetEnabledCustomBrands(), b => b.Id == "vortex_energy");

        Assert.True(repo.TryGetOverride("BB", out CatalogBrandOverride bbOv));
        Assert.Equal(70, bbOv.MinReputation);
    }
}
