using System;
using System.Collections.Generic;
using System.Linq;
using GoFootPatrocinios.Config;

namespace GoFootPatrocinios.Features.OfferGeneration;

public readonly record struct OfferCandidate(
    string Id,
    int Type,
    int MinReputation,
    int MaxReputation);

public readonly record struct SelectedOffer(
    string Id,
    int OfferedLevel);

/// <summary>
/// Seleção pura de ofertas de patrocínio com variedade de modalidades e fallback escalável (sem dependência de Godot).
/// </summary>
public static class OfferSelector
{
    public static List<SelectedOffer> SelectOffers(
        IReadOnlyList<OfferCandidate> allSponsors,
        int teamReputation,
        string? currentSponsorId,
        int currentLevel,
        OfferGenerationConfig cfg,
        Random? rng = null)
    {
        var result = new List<SelectedOffer>();
        if (allSponsors == null || allSponsors.Count == 0)
        {
            return result;
        }

        int targetCount = Math.Clamp(cfg.OfferCount, 1, 8);
        rng ??= Random.Shared;

        var usedIds = new HashSet<string>(StringComparer.Ordinal);

        // Slot 1: renovação da marca atual com progressão de fidelidade.
        if (cfg.KeepCurrentSponsorInSlotOne && !string.IsNullOrWhiteSpace(currentSponsorId))
        {
            OfferCandidate? current = allSponsors.FirstOrDefault(
                s => string.Equals(s.Id, currentSponsorId, StringComparison.Ordinal));
            if (current.HasValue && !string.IsNullOrEmpty(current.Value.Id))
            {
                result.Add(new SelectedOffer(current.Value.Id, Math.Clamp(currentLevel + 1, 1, 3)));
                usedIds.Add(current.Value.Id);
            }
        }

        if (result.Count >= targetCount)
        {
            return result;
        }

        // Pool elegível por reputação; se insuficiente, completa com os mais próximos da faixa.
        List<OfferCandidate> eligible = allSponsors
            .Where(s => !string.IsNullOrWhiteSpace(s.Id) && !usedIds.Contains(s.Id))
            .Where(s => teamReputation >= s.MinReputation && teamReputation <= s.MaxReputation)
            .ToList();

        int needed = targetCount - result.Count;
        if (eligible.Count < needed)
        {
            var eligibleIds = new HashSet<string>(eligible.Select(s => s.Id), StringComparer.Ordinal);
            IEnumerable<OfferCandidate> fallback = allSponsors
                .Where(s => !string.IsNullOrWhiteSpace(s.Id) && !usedIds.Contains(s.Id) && !eligibleIds.Contains(s.Id))
                .OrderBy(s => DistanceToRange(teamReputation, s.MinReputation, s.MaxReputation))
                .ThenBy(_ => rng.Next())
                .Take(needed - eligible.Count);
            eligible.AddRange(fallback);
        }

        Shuffle(eligible, rng);

        // Variedade garantida: tenta incluir pelo menos 1 marca de cada tipo ausente (1, 2, 3).
        if (cfg.GuaranteeTypeVariety && eligible.Count > 0)
        {
            var presentTypes = new HashSet<int>();
            foreach (SelectedOffer existing in result)
            {
                OfferCandidate match = allSponsors.FirstOrDefault(s => string.Equals(s.Id, existing.Id, StringComparison.Ordinal));
                if (!string.IsNullOrEmpty(match.Id))
                {
                    presentTypes.Add(Math.Clamp(match.Type, 1, 3));
                }
            }

            int[] typeOrder = [1, 2, 3];
            Shuffle(typeOrder, rng);

            foreach (int sponsorType in typeOrder)
            {
                if (result.Count >= targetCount)
                {
                    break;
                }

                if (presentTypes.Contains(sponsorType))
                {
                    continue;
                }

                int idx = eligible.FindIndex(s => Math.Clamp(s.Type, 1, 3) == sponsorType);
                if (idx >= 0)
                {
                    OfferCandidate chosen = eligible[idx];
                    eligible.RemoveAt(idx);
                    if (usedIds.Add(chosen.Id))
                    {
                        result.Add(new SelectedOffer(chosen.Id, 1));
                        presentTypes.Add(sponsorType);
                    }
                }
            }
        }

        // Preenche os slots restantes aleatoriamente.
        foreach (OfferCandidate candidate in eligible)
        {
            if (result.Count >= targetCount)
            {
                break;
            }

            if (usedIds.Add(candidate.Id))
            {
                result.Add(new SelectedOffer(candidate.Id, 1));
            }
        }

        return result;
    }

    public static int DistanceToRange(int value, int min, int max)
    {
        if (value < min) return min - value;
        if (value > max) return value - max;
        return 0;
    }

    private static void Shuffle<T>(IList<T> list, Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
