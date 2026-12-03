using GoFootPatrocinios.Config;
using GoFootPatrocinios.Features.ContractManagement;
using Xunit;

namespace GoFootPatrocinios.Tests;

public sealed class ContractActionTests
{
    [Fact]
    public void CalculateTerminationFee_RespectsMinimumAndZeroWhenExpired()
    {
        var cfg = new ContractManagementConfig
        {
            TerminationFeePercentOfRemaining = 0.35,
            MinimumTerminationFee = 50_000L
        };

        // Contrato vencido -> sem multa
        Assert.Equal(0L, ContractActionCalculator.CalculateTerminationFee(500_000L, 0, cfg));

        // Clube pequeno -> aplica multa mínima
        Assert.Equal(50_000L, ContractActionCalculator.CalculateTerminationFee(10_000L, 6, cfg));

        // Clube grande (500k * 10 meses * 35% = 1.75M)
        Assert.Equal(1_750_000L, ContractActionCalculator.CalculateTerminationFee(500_000L, 10, cfg));
    }

    [Fact]
    public void SuggestSafeRenewalValue_FixesType3CashbackOverflowBug()
    {
        // No vanilla, Tipo 3 somava +1000 (3% virava 1003%!). Deve subir +1% até o teto de 15%.
        Assert.Equal(4L, ContractActionCalculator.SuggestSafeRenewalValue(3, 3L, monthsRemaining: 6, reputation: 70));
        Assert.Equal(15L, ContractActionCalculator.SuggestSafeRenewalValue(3, 15L, monthsRemaining: 6, reputation: 70));

        // Tipo 2 sobe pelo menos +1
        long type2 = ContractActionCalculator.SuggestSafeRenewalValue(2, 13L, monthsRemaining: 4, reputation: 80);
        Assert.True(type2 >= 14L && type2 <= 16L, $"Valor inesperado para Tipo 2: {type2}");

        // Tipo 1 arredonda para múltiplos de 1000
        long type1 = ContractActionCalculator.SuggestSafeRenewalValue(1, 50_000L, monthsRemaining: 6, reputation: 70);
        Assert.True(type1 >= 51_000L && type1 % 1000L == 0L, $"Valor inesperado para Tipo 1: {type1}");
    }

    [Fact]
    public void EstimateRenewalChance_IncreasesOverContractDurationAndClamps()
    {
        double early = ContractActionCalculator.EstimateRenewalChance(100_000L, 110_000L, monthsRemaining: 11);
        double late = ContractActionCalculator.EstimateRenewalChance(100_000L, 110_000L, monthsRemaining: 1);

        Assert.True(late > early);
        Assert.InRange(early, 0.03, 0.90);
        Assert.InRange(late, 0.03, 0.90);
    }
}
