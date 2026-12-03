using System;
using System.Collections.Generic;
using Godot;

namespace GoFootPatrocinios.Features.CustomLogos;

/// <summary>
/// Cache de Texture2D para logos carregadas do disco e fallback procedural para marcas sem PNG.
/// </summary>
internal sealed class LogoTextureCache
{
    private static readonly Color[] FallbackPalette =
    [
        new Color(0.08f, 0.56f, 0.34f), // verde esmeralda
        new Color(0.85f, 0.56f, 0.08f), // âmbar/dourado
        new Color(0.42f, 0.28f, 0.85f), // índigo/violeta
        new Color(0.80f, 0.20f, 0.22f), // vermelho
        new Color(0.05f, 0.58f, 0.68f), // ciano
        new Color(0.14f, 0.44f, 0.82f)  // azul
    ];

    private readonly Dictionary<string, Texture2D?> _diskCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D> _fallbackCache = new(StringComparer.OrdinalIgnoreCase);

    public bool TryLoadFromDisk(string sponsorId, LogoResolver resolver, out Texture2D? texture)
    {
        if (_diskCache.TryGetValue(sponsorId, out texture))
        {
            return texture != null;
        }

        string? filePath = resolver.FindLogoFile(sponsorId);
        if (string.IsNullOrEmpty(filePath))
        {
            _diskCache[sponsorId] = null;
            texture = null;
            return false;
        }

        try
        {
            Image image = Image.LoadFromFile(filePath);
            if (image == null || image.IsEmpty())
            {
                ModLogger.Warn($"[CustomLogos] Imagem inválida ou vazia em '{filePath}'.");
                _diskCache[sponsorId] = null;
                texture = null;
                return false;
            }

            ImageTexture created = ImageTexture.CreateFromImage(image);
            _diskCache[sponsorId] = created;
            texture = created;
            return true;
        }
        catch (Exception ex)
        {
            ModLogger.Warn($"[CustomLogos] Erro ao carregar logo '{filePath}': {ex.Message}");
            _diskCache[sponsorId] = null;
            texture = null;
            return false;
        }
    }

    public Texture2D GetOrCreateProceduralFallback(string sponsorId)
    {
        if (_fallbackCache.TryGetValue(sponsorId, out Texture2D? cached))
        {
            return cached;
        }

        Texture2D generated = BuildEmblemTexture(sponsorId);
        _fallbackCache[sponsorId] = generated;
        return generated;
    }

    public void Clear()
    {
        _diskCache.Clear();
        _fallbackCache.Clear();
    }

    /// <summary>
    /// Gera um emblema vetorial simples (160x64) com faixa diagonal e borda metálica para evitar
    /// espaço vazio quando uma marca customizada ainda não possui PNG dedicado.
    /// </summary>
    private static ImageTexture BuildEmblemTexture(string sponsorId)
    {
        const int w = 160;
        const int h = 64;
        const int radius = 12;

        uint hash = StableHash(sponsorId);
        Color primary = FallbackPalette[hash % (uint)FallbackPalette.Length];
        Color dark = primary.Darkened(0.32f);
        Color accent = primary.Lightened(0.38f);
        Color border = new(0.95f, 0.96f, 0.98f, 0.92f);

        Image img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);

        for (int y = 0; y < h; y++)
        {
            float vy = (float)y / (h - 1);
            for (int x = 0; x < w; x++)
            {
                if (!IsInsideRoundedRect(x, y, w, h, radius, out float edgeDist))
                {
                    img.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
                    continue;
                }

                if (edgeDist < 2.2f)
                {
                    img.SetPixel(x, y, border);
                    continue;
                }

                // Gradiente vertical + faixa diagonal estilizada.
                Color pixel = dark.Lerp(primary, 1f - vy * 0.65f);
                int diag = x + y;
                if (diag >= 76 && diag <= 94)
                {
                    pixel = pixel.Lerp(accent, 0.55f);
                }
                else if (diag >= 100 && diag <= 106)
                {
                    pixel = pixel.Lerp(border, 0.45f);
                }

                // Centro estilizado (losango geométrico).
                int cx = Math.Abs(x - w / 2);
                int cy = Math.Abs(y - h / 2);
                int diamond = cx * 2 + cy * 3;
                if (diamond <= 42 && diamond >= 32)
                {
                    pixel = border;
                }
                else if (diamond < 32)
                {
                    pixel = primary.Lightened(0.18f);
                }

                img.SetPixel(x, y, pixel);
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static bool IsInsideRoundedRect(int x, int y, int w, int h, int r, out float edgeDist)
    {
        int dx = Math.Min(x, w - 1 - x);
        int dy = Math.Min(y, h - 1 - y);
        if (dx >= r || dy >= r)
        {
            edgeDist = Math.Min(dx, dy);
            return true;
        }

        float cx = r - dx;
        float cy = r - dy;
        float dist = MathF.Sqrt(cx * cx + cy * cy);
        edgeDist = r - dist;
        return dist <= r;
    }

    private static uint StableHash(string text)
    {
        unchecked
        {
            uint hash = 2166136261u;
            foreach (char c in text.ToLowerInvariant())
            {
                hash ^= c;
                hash *= 16777619u;
            }
            return hash;
        }
    }
}
