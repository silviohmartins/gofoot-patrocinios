using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HarmonyLib;

namespace GoFootPatrocinios.Features.CustomCatalog;

[HarmonyPatch(typeof(SponsorCatalog))]
internal static class SponsorCatalogPatches
{
    [HarmonyPatch(nameof(SponsorCatalog.GetAll))]
    [HarmonyPostfix]
    private static void GetAll_Postfix(ref List<Dictionary<string, Variant>> __result)
    {
        if (!CustomCatalogFeature.IsActive || __result == null)
        {
            return;
        }

        CatalogRepository repo = CustomCatalogFeature.Repository;
        var merged = new List<Dictionary<string, Variant>>(__result.Count + repo.CustomBrands.Count);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (Dictionary<string, Variant> vanilla in __result)
        {
            string id = ReadId(vanilla);
            if (string.IsNullOrEmpty(id))
            {
                merged.Add(vanilla);
                continue;
            }

            if (repo.TryGetCustomBrand(id, out CatalogBrandDefinition replacement))
            {
                seenIds.Add(id);
                if (replacement.Enabled)
                {
                    merged.Add(ToVariantDict(replacement));
                }
                continue;
            }

            if (repo.TryGetOverride(id, out CatalogBrandOverride ov))
            {
                ApplyOverride(vanilla, ov);
                if (ov.Enabled.HasValue && !ov.Enabled.Value)
                {
                    seenIds.Add(id);
                    continue;
                }
            }

            seenIds.Add(id);
            merged.Add(vanilla);
        }

        foreach (CatalogBrandDefinition brand in repo.GetEnabledCustomBrands())
        {
            if (seenIds.Add(brand.Id))
            {
                merged.Add(ToVariantDict(brand));
            }
        }

        __result = merged;
    }

    [HarmonyPatch(nameof(SponsorCatalog.GetById), new[] { typeof(string) })]
    [HarmonyPostfix]
    private static void GetById_Postfix(string sponsorId, ref Dictionary<string, Variant>? __result)
    {
        if (!CustomCatalogFeature.IsActive || string.IsNullOrWhiteSpace(sponsorId))
        {
            return;
        }

        CatalogRepository repo = CustomCatalogFeature.Repository;

        if (repo.TryGetCustomBrand(sponsorId, out CatalogBrandDefinition custom))
        {
            __result = ToVariantDict(custom);
            return;
        }

        if (__result != null && repo.TryGetOverride(sponsorId, out CatalogBrandOverride ov))
        {
            ApplyOverride(__result, ov);
        }
    }

    [HarmonyPatch(nameof(SponsorCatalog.GameSponsors))]
    [HarmonyPostfix]
    private static void GameSponsors_Postfix(ref IEnumerable<Dictionary<string, Variant>> __result)
    {
        if (!CustomCatalogFeature.IsActive || __result == null)
        {
            return;
        }

        CatalogRepository repo = CustomCatalogFeature.Repository;
        var list = new List<Dictionary<string, Variant>>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (Dictionary<string, Variant> vanilla in __result)
        {
            string id = ReadId(vanilla);
            if (!string.IsNullOrEmpty(id))
            {
                if (repo.TryGetCustomBrand(id, out CatalogBrandDefinition replacement))
                {
                    seenIds.Add(id);
                    list.Add(ToVariantDict(replacement));
                    continue;
                }

                if (repo.TryGetOverride(id, out CatalogBrandOverride ov))
                {
                    ApplyOverride(vanilla, ov);
                }

                seenIds.Add(id);
            }

            list.Add(vanilla);
        }

        foreach (CatalogBrandDefinition custom in repo.CustomBrands.Values)
        {
            if (seenIds.Add(custom.Id))
            {
                list.Add(ToVariantDict(custom));
            }
        }

        __result = list;
    }

    internal static Dictionary<string, Variant> ToVariantDict(CatalogBrandDefinition brand)
    {
        var prog = new Godot.Collections.Array();
        foreach (long v in brand.ProgressionValues)
        {
            prog.Add(v);
        }

        return new Dictionary<string, Variant>(StringComparer.Ordinal)
        {
            ["id"] = brand.Id,
            ["name"] = brand.Name,
            ["marcareal"] = brand.MarcaReal,
            ["link"] = brand.Link,
            ["level"] = 1,
            ["min_reputation"] = brand.MinReputation,
            ["max_reputation"] = brand.MaxReputation,
            ["type"] = brand.Type,
            ["value"] = brand.Value,
            ["progression_values"] = prog,
            ["description"] = brand.Description,
            ["enabled"] = brand.Enabled
        };
    }

    private static void ApplyOverride(Dictionary<string, Variant> dict, CatalogBrandOverride ov)
    {
        if (!string.IsNullOrWhiteSpace(ov.Name)) dict["name"] = ov.Name.Trim();
        if (ov.Type.HasValue) dict["type"] = Math.Clamp(ov.Type.Value, 1, 3);
        if (ov.MinReputation.HasValue) dict["min_reputation"] = Math.Clamp(ov.MinReputation.Value, 0, 100);
        if (ov.MaxReputation.HasValue) dict["max_reputation"] = Math.Clamp(ov.MaxReputation.Value, 0, 100);
        if (ov.Value.HasValue && ov.Value.Value > 0) dict["value"] = ov.Value.Value;
        if (ov.ProgressionValues != null && ov.ProgressionValues.Length > 0)
        {
            var prog = new Godot.Collections.Array();
            foreach (long v in ov.ProgressionValues)
            {
                prog.Add(Math.Max(1L, v));
            }
            dict["progression_values"] = prog;
            if (!ov.Value.HasValue)
            {
                dict["value"] = Math.Max(1L, ov.ProgressionValues[0]);
            }
        }
        if (ov.Description != null) dict["description"] = ov.Description.Trim();
        if (ov.MarcaReal.HasValue) dict["marcareal"] = ov.MarcaReal.Value;
        if (ov.Link != null) dict["link"] = ov.Link.Trim();
        if (ov.Enabled.HasValue) dict["enabled"] = ov.Enabled.Value;
    }

    private static string ReadId(Dictionary<string, Variant> dict)
        => dict.TryGetValue("id", out Variant val) ? val.AsString() : string.Empty;
}
