using System;
using System.Collections.Generic;
using System.IO;

namespace GoFootPatrocinios.Features.CustomLogos;

/// <summary>
/// Resolve caminhos de logos customizadas no disco (puro .NET, testável sem Godot).
/// </summary>
public sealed class LogoResolver
{
    public static readonly string[] SupportedExtensions = ["png", "webp", "jpg", "jpeg"];

    private readonly List<string> _searchDirectories = new();

    public IReadOnlyList<string> SearchDirectories => _searchDirectories;

    public void Configure(string folderName, string? configDirectory, string? modDirectory)
    {
        _searchDirectories.Clear();
        string safeFolder = string.IsNullOrWhiteSpace(folderName) ? "logos" : folderName.Trim();

        // Prioridade 1: pasta do usuário (ConfigDirectory/logos) — permite sobrescrever logos vanilla ou do mod.
        if (!string.IsNullOrWhiteSpace(configDirectory))
        {
            string userDir = Path.Combine(configDirectory, safeFolder);
            _searchDirectories.Add(userDir);
        }

        // Prioridade 2: pasta embutida do mod (ModDirectory/logos).
        if (!string.IsNullOrWhiteSpace(modDirectory))
        {
            string modDir = Path.Combine(modDirectory, safeFolder);
            if (!_searchDirectories.Contains(modDir, StringComparer.OrdinalIgnoreCase))
            {
                _searchDirectories.Add(modDir);
            }
        }
    }

    public void EnsureUserLogoDirectoryExists(Action<string>? onWarn = null)
    {
        if (_searchDirectories.Count == 0)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(_searchDirectories[0]);
        }
        catch (Exception ex)
        {
            onWarn?.Invoke($"Não foi possível criar diretório de logos '{_searchDirectories[0]}': {ex.Message}");
        }
    }

    public string? FindLogoFile(string sponsorId)
    {
        if (!IsSafeSponsorId(sponsorId))
        {
            return null;
        }

        string trimmed = sponsorId.Trim();
        string lower = trimmed.ToLowerInvariant();

        foreach (string dir in _searchDirectories)
        {
            if (!Directory.Exists(dir))
            {
                continue;
            }

            foreach (string ext in SupportedExtensions)
            {
                string exactPath = Path.Combine(dir, $"{trimmed}.{ext}");
                if (File.Exists(exactPath))
                {
                    return exactPath;
                }

                if (!string.Equals(trimmed, lower, StringComparison.Ordinal))
                {
                    string lowerPath = Path.Combine(dir, $"{lower}.{ext}");
                    if (File.Exists(lowerPath))
                    {
                        return lowerPath;
                    }
                }
            }
        }

        return null;
    }

    public static bool IsSafeSponsorId(string? sponsorId)
    {
        if (string.IsNullOrWhiteSpace(sponsorId))
        {
            return false;
        }

        string trimmed = sponsorId.Trim();
        if (trimmed.Contains("..", StringComparison.Ordinal) ||
            trimmed.IndexOfAny(['/', '\\', ':', '*', '?', '"', '<', '>', '|']) >= 0)
        {
            return false;
        }

        return true;
    }
}
