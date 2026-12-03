using System;
using System.Collections.Generic;
using Godot;
using GoFootPatrocinios.Config;

namespace GoFootPatrocinios.Features.MultiSlotSponsors;

/// <summary>
/// Persistência limpa dos slots extras em saveData["mod_sponsor_slots"] usando exclusivamente tipos Variant nativos.
/// </summary>
internal static class MultiSlotStore
{
    public const string SaveDataKey = "mod_sponsor_slots";

    public static Godot.Collections.Dictionary<string, Variant>? GetRoot(
        Dictionary<string, Variant>? saveData,
        bool createIfMissing)
    {
        if (saveData == null)
        {
            return null;
        }

        if (saveData.TryGetValue(SaveDataKey, out Variant existing) &&
            existing.VariantType == Variant.Type.Dictionary)
        {
            return existing.AsGodotDictionary<string, Variant>();
        }

        if (!createIfMissing)
        {
            return null;
        }

        var root = new Godot.Collections.Dictionary<string, Variant>();
        saveData[SaveDataKey] = root;
        return root;
    }

    public static Godot.Collections.Dictionary<string, Variant>? GetTeamSlots(
        Dictionary<string, Variant>? saveData,
        string teamId,
        bool createIfMissing)
    {
        if (string.IsNullOrEmpty(teamId))
        {
            return null;
        }

        Godot.Collections.Dictionary<string, Variant>? root = GetRoot(saveData, createIfMissing);
        if (root == null)
        {
            return null;
        }

        if (root.TryGetValue(teamId, out Variant existing) &&
            existing.VariantType == Variant.Type.Dictionary)
        {
            return existing.AsGodotDictionary<string, Variant>();
        }

        if (!createIfMissing)
        {
            return null;
        }

        var teamDict = new Godot.Collections.Dictionary<string, Variant>();
        root[teamId] = teamDict;
        return teamDict;
    }

    public static Godot.Collections.Dictionary<string, Variant>? GetSlotContract(
        Dictionary<string, Variant>? saveData,
        string teamId,
        string slotId)
    {
        Godot.Collections.Dictionary<string, Variant>? teamSlots = GetTeamSlots(saveData, teamId, createIfMissing: false);
        if (teamSlots == null || !teamSlots.TryGetValue(slotId, out Variant val) || val.VariantType != Variant.Type.Dictionary)
        {
            return null;
        }

        return val.AsGodotDictionary<string, Variant>();
    }

    public static bool SignSlotContract(
        Dictionary<string, Variant> saveData,
        string teamId,
        SponsorSlotConfig slotConfig,
        Dictionary<string, Variant> sponsorDef)
    {
        if (saveData == null || string.IsNullOrEmpty(teamId) || slotConfig == null || sponsorDef == null)
        {
            return false;
        }

        string sponsorId = ReadString(sponsorDef, "id");
        if (string.IsNullOrEmpty(sponsorId))
        {
            return false;
        }

        Godot.Collections.Dictionary<string, Variant>? teamSlots = GetTeamSlots(saveData, teamId, createIfMissing: true);
        if (teamSlots == null)
        {
            return false;
        }

        Godot.Collections.Dictionary<string, Variant>? existing = GetSlotContract(saveData, teamId, slotConfig.Id);
        string previousId = existing != null ? ReadString(existing, "sponsor_id") : string.Empty;
        int previousLevel = existing != null ? ReadInt(existing, "level", 1) : 0;
        long previousTotal = existing != null && string.Equals(previousId, sponsorId, StringComparison.Ordinal)
            ? ReadLong(existing, "total_earned", 0L)
            : 0L;

        int level = MultiSlotCalculator.ComputeNextLevel(previousId, previousLevel, sponsorId);
        int type = Math.Clamp(ReadInt(sponsorDef, "type", 1), 1, 3);
        long value = ResolveSponsorValue(sponsorDef, level);
        string currentDate = GetCurrentDate(saveData);
        int currentYear = GetCurrentYear(saveData);

        var contract = new Godot.Collections.Dictionary<string, Variant>
        {
            ["slot_id"] = slotConfig.Id,
            ["slot_name"] = slotConfig.DisplayName,
            ["sponsor_id"] = sponsorId,
            ["sponsor_name"] = ReadString(sponsorDef, "name", sponsorId),
            ["type"] = type,
            ["value"] = value,
            ["level"] = level,
            ["revenue_share"] = slotConfig.RevenueShare,
            ["signed_date"] = currentDate,
            ["contract_months"] = 12,
            ["season_year"] = currentYear,
            ["season_earned"] = 0L,
            ["total_earned"] = previousTotal,
            ["last_retainer_month"] = string.Empty
        };

        teamSlots[slotConfig.Id] = contract;
        return true;
    }

    public static bool RemoveSlotContract(Dictionary<string, Variant>? saveData, string teamId, string slotId)
    {
        Godot.Collections.Dictionary<string, Variant>? teamSlots = GetTeamSlots(saveData, teamId, createIfMissing: false);
        if (teamSlots == null || !teamSlots.ContainsKey(slotId))
        {
            return false;
        }

        teamSlots.Remove(slotId);
        return true;
    }

    public static HashSet<string> GetActiveUsedBrandIds(
        Dictionary<string, Variant> saveData,
        string teamId,
        string? excludeSlotId = null)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);

        string masterId = SponsorService.GetTeamSponsorId(saveData, teamId);
        if (!string.IsNullOrEmpty(masterId))
        {
            used.Add(masterId);
        }

        Godot.Collections.Dictionary<string, Variant>? teamSlots = GetTeamSlots(saveData, teamId, createIfMissing: false);
        if (teamSlots == null)
        {
            return used;
        }

        string currentDate = GetCurrentDate(saveData);
        foreach (Variant keyVar in teamSlots.Keys)
        {
            string slotId = keyVar.AsString();
            if (!string.IsNullOrEmpty(excludeSlotId) && string.Equals(slotId, excludeSlotId, StringComparison.Ordinal))
            {
                continue;
            }

            if (!teamSlots.TryGetValue(slotId, out Variant entryVar) || entryVar.VariantType != Variant.Type.Dictionary)
            {
                continue;
            }

            Godot.Collections.Dictionary<string, Variant> contract = entryVar.AsGodotDictionary<string, Variant>();
            if (GetMonthsRemaining(saveData, contract, currentDate) > 0)
            {
                string spId = ReadString(contract, "sponsor_id");
                if (!string.IsNullOrEmpty(spId))
                {
                    used.Add(spId);
                }
            }
        }

        return used;
    }

    public static int GetMonthsRemaining(
        Dictionary<string, Variant> saveData,
        Godot.Collections.Dictionary<string, Variant> contract,
        string? cachedCurrentDate = null)
    {
        string signedDate = ReadString(contract, "signed_date");
        int contractMonths = ReadInt(contract, "contract_months", 12);
        string currentDate = cachedCurrentDate ?? GetCurrentDate(saveData);
        return MultiSlotCalculator.GetMonthsRemaining(signedDate, currentDate, contractMonths);
    }

    public static (int ActiveCount, long CombinedMonthlyEuro) GetSummary(
        Dictionary<string, Variant>? saveData,
        string teamId)
    {
        if (saveData == null || string.IsNullOrEmpty(teamId))
        {
            return (0, 0L);
        }

        Godot.Collections.Dictionary<string, Variant>? teamSlots = GetTeamSlots(saveData, teamId, createIfMissing: false);
        if (teamSlots == null || teamSlots.Count == 0)
        {
            return (0, 0L);
        }

        Dictionary<string, Variant>? teamCopy = TeamService.GetTeamCopy(saveData, teamId);
        int rep = ClubEconomy.RoundedReputation(teamCopy);
        string currentDate = GetCurrentDate(saveData);

        int active = 0;
        long monthlySum = 0L;

        foreach (SponsorSlotConfig slotCfg in PatrociniosConfig.Current.MultiSlotSponsors.ExtraSlots)
        {
            if (!teamSlots.TryGetValue(slotCfg.Id, out Variant val) || val.VariantType != Variant.Type.Dictionary)
            {
                continue;
            }

            Godot.Collections.Dictionary<string, Variant> contract = val.AsGodotDictionary<string, Variant>();
            if (GetMonthsRemaining(saveData, contract, currentDate) <= 0)
            {
                continue;
            }

            active++;
            int type = ReadInt(contract, "type", 1);
            long value = ReadLong(contract, "value", 0L);
            double share = ReadDouble(contract, "revenue_share", slotCfg.RevenueShare);
            long masterMonthly = SponsorService.CalculateMonthlyRetainer(type, value, rep);
            monthlySum += MultiSlotCalculator.ScaleAmount(masterMonthly, share);
        }

        return (active, monthlySum);
    }

    public static void ResetSeasonIfNeeded(Dictionary<string, Variant> saveData, Godot.Collections.Dictionary<string, Variant> contract)
    {
        int currentYear = GetCurrentYear(saveData);
        if (ReadInt(contract, "season_year", currentYear) != currentYear)
        {
            contract["season_year"] = currentYear;
            contract["season_earned"] = 0L;
        }
    }

    public static long ResolveSponsorValue(Dictionary<string, Variant> sponsor, int level)
    {
        int clamped = Math.Clamp(level, 1, 3);
        if (sponsor.TryGetValue("progression_values", out Variant progVal) && progVal.VariantType == Variant.Type.Array)
        {
            Godot.Collections.Array arr = progVal.AsGodotArray();
            if (arr.Count > 0)
            {
                return arr[Math.Clamp(clamped - 1, 0, arr.Count - 1)].AsInt64();
            }
        }

        return sponsor.TryGetValue("value", out Variant v) ? v.AsInt64() : 0L;
    }

    public static string GetCurrentDate(Dictionary<string, Variant> saveData)
    {
        if (saveData.TryGetValue("current_date", out Variant d) && !string.IsNullOrWhiteSpace(d.AsString()))
        {
            return d.AsString();
        }

        int year = GetCurrentYear(saveData);
        return $"{year:D4}-01-01";
    }

    public static int GetCurrentYear(Dictionary<string, Variant> saveData)
        => saveData.TryGetValue("current_year", out Variant y) && y.AsInt32() > 0 ? y.AsInt32() : 2026;

    public static string ReadString(Dictionary<string, Variant> d, string key, string fallback = "")
        => d.TryGetValue(key, out Variant v) ? v.AsString() : fallback;

    public static string ReadString(Godot.Collections.Dictionary<string, Variant> d, string key, string fallback = "")
        => d.TryGetValue(key, out Variant v) ? v.AsString() : fallback;

    public static int ReadInt(Dictionary<string, Variant> d, string key, int fallback = 0)
        => d.TryGetValue(key, out Variant v) ? v.AsInt32() : fallback;

    public static int ReadInt(Godot.Collections.Dictionary<string, Variant> d, string key, int fallback = 0)
        => d.TryGetValue(key, out Variant v) ? v.AsInt32() : fallback;

    public static long ReadLong(Godot.Collections.Dictionary<string, Variant> d, string key, long fallback = 0L)
        => d.TryGetValue(key, out Variant v) ? v.AsInt64() : fallback;

    public static double ReadDouble(Godot.Collections.Dictionary<string, Variant> d, string key, double fallback = 0.0)
        => d.TryGetValue(key, out Variant v) ? v.AsDouble() : fallback;
}
