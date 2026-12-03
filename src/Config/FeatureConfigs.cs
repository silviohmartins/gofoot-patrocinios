using System;
using System.Collections.Generic;

namespace GoFootPatrocinios.Config;

public sealed class CustomCatalogConfig
{
    public bool Enabled { get; set; } = true;
    public bool IncludeBuiltInBrands { get; set; } = true;
    public bool FixVanillaProgressionStagnation { get; set; } = true;
    public string ExternalBrandsFile { get; set; } = "brands.json";
}

public sealed class CustomLogosConfig
{
    public bool Enabled { get; set; } = true;
    public string LogosFolderName { get; set; } = "logos";
    public bool GenerateProceduralFallback { get; set; } = true;
}

public sealed class PaymentFormulasConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Exibe na UI (DescribePayment) os valores reais pagos por partida/torcedor em vez do valor bruto.
    /// </summary>
    public bool TransparentUiDescription { get; set; } = true;

    /// <summary>
    /// Aplica fórmulas rebalanceadas (Tipo 1 escalando com reputação, Tipo 2 ajustado para público visitante, Tipo 3 escalando com nível).
    /// Se false, mantém as fórmulas numéricas do jogo base (aplicando apenas TransparentUiDescription / AwayAttendanceFactor se ativos).
    /// </summary>
    public bool RebalanceFormulas { get; set; } = true;

    /// <summary>
    /// Fração do valor bruto paga por partida no Tipo 1 (vanilla = 0.40; rebalanceado padrão = 0.35).
    /// </summary>
    public double Type1MatchRate { get; set; } = 0.35;

    /// <summary>
    /// Multiplicador base da parcela mensal do Tipo 1 em reputação 0 (soma-se Type1MonthlyRepSlope * (rep/100)).
    /// </summary>
    public double Type1MonthlyBaseMultiplier { get; set; } = 1.20;

    /// <summary>
    /// Acréscimo de multiplicador mensal do Tipo 1 em reputação 100.
    /// </summary>
    public double Type1MonthlyRepSlope { get; set; } = 1.80;

    /// <summary>
    /// Fração do valor bruto paga por torcedor no Tipo 2 (vanilla = 0.15; rebalanceado padrão = 0.20).
    /// </summary>
    public double Type2MatchRate { get; set; } = 0.20;

    /// <summary>
    /// Fração do público considerada para o clube visitante no Tipo 2 (0.0 = somente mandante; 0.15 = setor visitante; 1.0 = bug vanilla).
    /// </summary>
    public double AwayAttendanceFactor { get; set; } = 0.15;

    /// <summary>
    /// Base mensal fixa (EUR) do Tipo 3 em reputação 0 (vanilla = 50000).
    /// </summary>
    public double Type3MonthlyBase { get; set; } = 65000.0;

    /// <summary>
    /// Incremento mensal por ponto de reputação (EUR) do Tipo 3 (vanilla = 2000).
    /// </summary>
    public double Type3MonthlyPerReputation { get; set; } = 2500.0;

    /// <summary>
    /// Bônus percentual na mensalidade do Tipo 3 para cada ponto percentual de cashback acima de 3% (ex.: 0.12 = +12% por ponto).
    /// </summary>
    public double Type3ValueScalePerPercent { get; set; } = 0.12;

    /// <summary>
    /// Quando true, impede pagamento por partida se o contrato tiver 0 meses restantes.
    /// </summary>
    public bool EnforceContractExpirationOnMatch { get; set; } = false;
}

public sealed class PerformanceBonusesConfig
{
    public bool Enabled { get; set; } = true;
    public double WinBonusPercentOfMonthly { get; set; } = 0.08;
    public double CleanSheetBonusPercentOfMonthly { get; set; } = 0.04;
    public double AwayWinExtraPercentOfMonthly { get; set; } = 0.03;
    public bool ApplyToNpcClubs { get; set; } = false;
}

public sealed class OfferGenerationConfig
{
    public bool Enabled { get; set; } = true;
    public int OfferCount { get; set; } = 4;
    public bool GuaranteeTypeVariety { get; set; } = true;
    public bool KeepCurrentSponsorInSlotOne { get; set; } = true;
}

public sealed class SponsorSlotConfig
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public double RevenueShare { get; set; } = 0.25;
    public int MinReputation { get; set; } = 0;
}

public sealed class MultiSlotSponsorsConfig
{
    public bool Enabled { get; set; } = true;
    public bool AllowSameBrandInMultipleSlots { get; set; } = false;
    public List<SponsorSlotConfig> ExtraSlots { get; set; } = CreateDefaultSlots();

    public static List<SponsorSlotConfig> CreateDefaultSlots() => new()
    {
        new SponsorSlotConfig { Id = "kit_supplier", DisplayName = "Fornecedor Esportivo", RevenueShare = 0.45, MinReputation = 0 },
        new SponsorSlotConfig { Id = "sleeve", DisplayName = "Manga", RevenueShare = 0.22, MinReputation = 20 },
        new SponsorSlotConfig { Id = "back", DisplayName = "Costas", RevenueShare = 0.28, MinReputation = 30 },
        new SponsorSlotConfig { Id = "shorts", DisplayName = "Calção", RevenueShare = 0.15, MinReputation = 40 }
    };
}

public sealed class ContractManagementConfig
{
    public bool Enabled { get; set; } = true;
    public bool EnableEarlyRenewal { get; set; } = true;
    public bool EnableTermination { get; set; } = true;

    /// <summary>
    /// Percentual do valor restante estimado do contrato cobrado como multa rescisória.
    /// </summary>
    public double TerminationFeePercentOfRemaining { get; set; } = 0.35;

    /// <summary>
    /// Multa mínima de rescisão (EUR).
    /// </summary>
    public long MinimumTerminationFee { get; set; } = 50_000L;
}

public sealed class NamingRightsConfig
{
    public bool Enabled { get; set; } = true;
    public int MinReputation { get; set; } = 55;
    public double AnnualOfferChance { get; set; } = 0.25;
    public long BaseAnnualPaymentAtMinRep { get; set; } = 1_500_000L;
    public long MaxAnnualPaymentAtRep100 { get; set; } = 12_000_000L;
    public int[] DurationOptionsYears { get; set; } = [1, 3, 5];
}

public sealed class JobChangeSponsorResetConfig
{
    public bool Enabled { get; set; } = true;
    public bool NotifyOnReset { get; set; } = true;
}
