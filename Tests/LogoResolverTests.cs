using System;
using System.IO;
using GoFootPatrocinios.Features.CustomLogos;
using Xunit;

namespace GoFootPatrocinios.Tests;

public sealed class LogoResolverTests : IDisposable
{
    private readonly string _root;
    private readonly string _configDir;
    private readonly string _modDir;

    public LogoResolverTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "gofoot-logos-test-" + Guid.NewGuid().ToString("N"));
        _configDir = Path.Combine(_root, "config");
        _modDir = Path.Combine(_root, "mod");
        Directory.CreateDirectory(Path.Combine(_configDir, "logos"));
        Directory.CreateDirectory(Path.Combine(_modDir, "logos"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void FindLogoFile_PrioritizesUserConfigOverModDirectory()
    {
        string modFile = Path.Combine(_modDir, "logos", "vortex_energy.png");
        string userFile = Path.Combine(_configDir, "logos", "vortex_energy.png");
        File.WriteAllBytes(modFile, [1, 2, 3]);
        File.WriteAllBytes(userFile, [4, 5, 6]);

        var resolver = new LogoResolver();
        resolver.Configure("logos", _configDir, _modDir);

        Assert.Equal(userFile, resolver.FindLogoFile("vortex_energy"));
    }

    [Fact]
    public void FindLogoFile_FallsBackToModDirectoryAndSupportsCaseInsensitiveLookup()
    {
        string modFile = Path.Combine(_modDir, "logos", "bb.webp");
        File.WriteAllBytes(modFile, [1, 2, 3]);

        var resolver = new LogoResolver();
        resolver.Configure("logos", _configDir, _modDir);

        Assert.Equal(modFile, resolver.FindLogoFile("BB"), StringComparer.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("../secret")]
    [InlineData("sub/logo")]
    [InlineData("sub\\logo")]
    public void IsSafeSponsorId_RejectsPathTraversalAndEmptyValues(string unsafeId)
    {
        Assert.False(LogoResolver.IsSafeSponsorId(unsafeId));
    }
}
