using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace GoFootPatrocinios.Config;

/// <summary>
/// Configuração raiz do mod. Cada módulo da seção 9.2 possui sua própria seção com flag <c>enabled</c>,
/// permitindo desligar ou remover qualquer funcionalidade individualmente sem impactar as demais.
/// </summary>
public sealed class PatrociniosConfig
{
    public const int CurrentConfigVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static string? _configFilePath;

    public static PatrociniosConfig Current { get; private set; } = CreateDefault();

    public int ConfigVersion { get; set; } = CurrentConfigVersion;

    public CustomCatalogConfig CustomCatalog { get; set; } = new();
    public CustomLogosConfig CustomLogos { get; set; } = new();
    public PaymentFormulasConfig PaymentFormulas { get; set; } = new();
    public PerformanceBonusesConfig PerformanceBonuses { get; set; } = new();
    public OfferGenerationConfig OfferGeneration { get; set; } = new();
    public MultiSlotSponsorsConfig MultiSlotSponsors { get; set; } = new();
    public ContractManagementConfig ContractManagement { get; set; } = new();
    public NamingRightsConfig NamingRights { get; set; } = new();
    public JobChangeSponsorResetConfig JobChangeSponsorReset { get; set; } = new();

    public static void Load(string configDirectory, Action<string>? onWarn = null)
    {
        try
        {
            Directory.CreateDirectory(configDirectory);
            _configFilePath = Path.Combine(configDirectory, "patrocinios.json");

            if (!File.Exists(_configFilePath))
            {
                Current = CreateDefault();
                Save(onWarn);
                return;
            }

            string json = File.ReadAllText(_configFilePath);
            PatrociniosConfig? loaded = JsonSerializer.Deserialize<PatrociniosConfig>(json, JsonOptions);
            bool needsMigration = loaded != null && loaded.ConfigVersion < CurrentConfigVersion;
            Current = ValidateAndNormalize(loaded, onWarn);

            if (needsMigration)
            {
                Save(onWarn);
            }
        }
        catch (Exception ex)
        {
            onWarn?.Invoke($"Falha ao ler patrocinios.json, usando padrão: {ex.Message}");
            Current = CreateDefault();
        }
    }

    public static void Save(Action<string>? onWarn = null)
    {
        if (string.IsNullOrWhiteSpace(_configFilePath))
        {
            return;
        }

        try
        {
            string? dir = Path.GetDirectoryName(_configFilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(Current, JsonOptions);
            File.WriteAllText(_configFilePath, json);
        }
        catch (Exception ex)
        {
            onWarn?.Invoke($"Falha ao salvar patrocinios.json: {ex.Message}");
        }
    }

    public static PatrociniosConfig CreateDefault() => new()
    {
        ConfigVersion = CurrentConfigVersion,
        CustomCatalog = new CustomCatalogConfig(),
        CustomLogos = new CustomLogosConfig(),
        PaymentFormulas = new PaymentFormulasConfig(),
        PerformanceBonuses = new PerformanceBonusesConfig(),
        OfferGeneration = new OfferGenerationConfig(),
        MultiSlotSponsors = new MultiSlotSponsorsConfig(),
        ContractManagement = new ContractManagementConfig(),
        NamingRights = new NamingRightsConfig(),
        JobChangeSponsorReset = new JobChangeSponsorResetConfig()
    };

    public static PatrociniosConfig ValidateAndNormalize(PatrociniosConfig? cfg, Action<string>? onWarn = null)
    {
        if (cfg == null)
        {
            return CreateDefault();
        }

        cfg.ConfigVersion = CurrentConfigVersion;

        cfg.CustomCatalog ??= new CustomCatalogConfig();
        if (string.IsNullOrWhiteSpace(cfg.CustomCatalog.ExternalBrandsFile))
        {
            cfg.CustomCatalog.ExternalBrandsFile = "brands.json";
        }

        cfg.CustomLogos ??= new CustomLogosConfig();
        if (string.IsNullOrWhiteSpace(cfg.CustomLogos.LogosFolderName))
        {
            cfg.CustomLogos.LogosFolderName = "logos";
        }

        cfg.PaymentFormulas ??= new PaymentFormulasConfig();
        var defPay = new PaymentFormulasConfig();
        cfg.PaymentFormulas.Type1MatchRate = Math.Clamp(Finite(cfg.PaymentFormulas.Type1MatchRate, defPay.Type1MatchRate), 0.01, 2.0);
        cfg.PaymentFormulas.Type1MonthlyBaseMultiplier = Math.Clamp(Finite(cfg.PaymentFormulas.Type1MonthlyBaseMultiplier, defPay.Type1MonthlyBaseMultiplier), 0.1, 10.0);
        cfg.PaymentFormulas.Type1MonthlyRepSlope = Math.Clamp(Finite(cfg.PaymentFormulas.Type1MonthlyRepSlope, defPay.Type1MonthlyRepSlope), 0.0, 10.0);
        cfg.PaymentFormulas.Type2MatchRate = Math.Clamp(Finite(cfg.PaymentFormulas.Type2MatchRate, defPay.Type2MatchRate), 0.01, 2.0);
        cfg.PaymentFormulas.AwayAttendanceFactor = Math.Clamp(Finite(cfg.PaymentFormulas.AwayAttendanceFactor, defPay.AwayAttendanceFactor), 0.0, 1.0);
        cfg.PaymentFormulas.Type3MonthlyBase = Math.Clamp(Finite(cfg.PaymentFormulas.Type3MonthlyBase, defPay.Type3MonthlyBase), 0.0, 2_000_000.0);
        cfg.PaymentFormulas.Type3MonthlyPerReputation = Math.Clamp(Finite(cfg.PaymentFormulas.Type3MonthlyPerReputation, defPay.Type3MonthlyPerReputation), 0.0, 50_000.0);
        cfg.PaymentFormulas.Type3ValueScalePerPercent = Math.Clamp(Finite(cfg.PaymentFormulas.Type3ValueScalePerPercent, defPay.Type3ValueScalePerPercent), 0.0, 1.0);

        cfg.PerformanceBonuses ??= new PerformanceBonusesConfig();
        var defBonus = new PerformanceBonusesConfig();
        cfg.PerformanceBonuses.WinBonusPercentOfMonthly = Math.Clamp(Finite(cfg.PerformanceBonuses.WinBonusPercentOfMonthly, defBonus.WinBonusPercentOfMonthly), 0.0, 1.0);
        cfg.PerformanceBonuses.CleanSheetBonusPercentOfMonthly = Math.Clamp(Finite(cfg.PerformanceBonuses.CleanSheetBonusPercentOfMonthly, defBonus.CleanSheetBonusPercentOfMonthly), 0.0, 1.0);
        cfg.PerformanceBonuses.AwayWinExtraPercentOfMonthly = Math.Clamp(Finite(cfg.PerformanceBonuses.AwayWinExtraPercentOfMonthly, defBonus.AwayWinExtraPercentOfMonthly), 0.0, 1.0);

        cfg.OfferGeneration ??= new OfferGenerationConfig();
        cfg.OfferGeneration.OfferCount = Math.Clamp(cfg.OfferGeneration.OfferCount, 1, 8);

        cfg.MultiSlotSponsors ??= new MultiSlotSponsorsConfig();
        cfg.MultiSlotSponsors.ExtraSlots = NormalizeSlots(cfg.MultiSlotSponsors.ExtraSlots, onWarn);

        cfg.ContractManagement ??= new ContractManagementConfig();
        var defContract = new ContractManagementConfig();
        cfg.ContractManagement.TerminationFeePercentOfRemaining = Math.Clamp(Finite(cfg.ContractManagement.TerminationFeePercentOfRemaining, defContract.TerminationFeePercentOfRemaining), 0.0, 2.0);
        cfg.ContractManagement.MinimumTerminationFee = Math.Clamp(cfg.ContractManagement.MinimumTerminationFee, 0L, 50_000_000L);

        cfg.NamingRights ??= new NamingRightsConfig();
        var defNr = new NamingRightsConfig();
        cfg.NamingRights.MinReputation = Math.Clamp(cfg.NamingRights.MinReputation, 0, 100);
        cfg.NamingRights.AnnualOfferChance = Math.Clamp(Finite(cfg.NamingRights.AnnualOfferChance, defNr.AnnualOfferChance), 0.0, 1.0);
        cfg.NamingRights.BaseAnnualPaymentAtMinRep = Math.Clamp(cfg.NamingRights.BaseAnnualPaymentAtMinRep, 50_000L, 100_000_000L);
        cfg.NamingRights.MaxAnnualPaymentAtRep100 = Math.Clamp(cfg.NamingRights.MaxAnnualPaymentAtRep100, cfg.NamingRights.BaseAnnualPaymentAtMinRep, 200_000_000L);
        if (cfg.NamingRights.DurationOptionsYears == null || cfg.NamingRights.DurationOptionsYears.Length == 0)
        {
            cfg.NamingRights.DurationOptionsYears = defNr.DurationOptionsYears;
        }
        else
        {
            int[] validDurations = cfg.NamingRights.DurationOptionsYears
                .Where(y => y >= 1 && y <= 15)
                .Distinct()
                .OrderBy(y => y)
                .ToArray();
            cfg.NamingRights.DurationOptionsYears = validDurations.Length > 0 ? validDurations : defNr.DurationOptionsYears;
        }

        cfg.JobChangeSponsorReset ??= new JobChangeSponsorResetConfig();

        return cfg;
    }

    private static List<SponsorSlotConfig> NormalizeSlots(List<SponsorSlotConfig>? slots, Action<string>? onWarn)
    {
        if (slots == null || slots.Count == 0)
        {
            return MultiSlotSponsorsConfig.CreateDefaultSlots();
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalized = new List<SponsorSlotConfig>();

        foreach (SponsorSlotConfig slot in slots)
        {
            if (slot == null || string.IsNullOrWhiteSpace(slot.Id))
            {
                onWarn?.Invoke("Slot extra de patrocínio ignorado por ID vazio.");
                continue;
            }

            string id = slot.Id.Trim();
            if (string.Equals(id, "master", StringComparison.OrdinalIgnoreCase))
            {
                onWarn?.Invoke("Slot extra com ID 'master' ignorado (reservado ao patrocinador principal vanilla).");
                continue;
            }

            if (!seen.Add(id))
            {
                onWarn?.Invoke($"Slot extra duplicado '{id}' ignorado.");
                continue;
            }

            normalized.Add(new SponsorSlotConfig
            {
                Id = id,
                DisplayName = string.IsNullOrWhiteSpace(slot.DisplayName) ? id : slot.DisplayName.Trim(),
                RevenueShare = Math.Clamp(Finite(slot.RevenueShare, 0.20), 0.05, 1.50),
                MinReputation = Math.Clamp(slot.MinReputation, 0, 100)
            });
        }

        return normalized.Count > 0 ? normalized : MultiSlotSponsorsConfig.CreateDefaultSlots();
    }

    private static double Finite(double value, double fallback)
        => double.IsFinite(value) ? value : fallback;
}
