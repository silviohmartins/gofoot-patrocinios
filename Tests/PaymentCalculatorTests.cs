using GoFootPatrocinios.Config;
using GoFootPatrocinios.Features.PaymentFormulas;
using Xunit;

namespace GoFootPatrocinios.Tests;

public sealed class PaymentCalculatorTests
{
    [Fact]
    public void VanillaMode_MatchesExactGameFormulas()
    {
        var vanillaCfg = new PaymentFormulasConfig { RebalanceFormulas = false };

        // Bunny Beast (Tipo 2, val=13, rep=80, attendance=40000)
        Assert.Equal(481_000L, PaymentCalculator.CalculateMonthlyRetainer(2, 13, 80, vanillaCfg));
        Assert.Equal(78_000L, PaymentCalculator.CalculateMatchPayment(2, 13, 40_000, vanillaCfg));
        Assert.Equal(1.95, PaymentCalculator.GetEffectivePerFanEuro(13, vanillaCfg), precision: 4);
        Assert.Equal(1.95m, PaymentCalculator.GetEffectivePerFanEuroDecimal(13, vanillaCfg));

        // Skål (Tipo 1, val=80000, rep=35)
        Assert.Equal(80_000L, PaymentCalculator.CalculateMonthlyRetainer(1, 80_000, 35, vanillaCfg));
        Assert.Equal(32_000L, PaymentCalculator.CalculateMatchPayment(1, 80_000, 0, vanillaCfg));

        // Pet shop AU (Tipo 3, val=3, rep=35)
        Assert.Equal(60_000L, PaymentCalculator.CalculateMonthlyRetainer(3, 3, 35, vanillaCfg));
        Assert.Equal(0L, PaymentCalculator.CalculateMatchPayment(3, 3, 20_000, vanillaCfg));
    }

    [Fact]
    public void RebalancedMode_ScalesType1WithReputationAndType3WithCashbackLevel()
    {
        var cfg = new PaymentFormulasConfig { RebalanceFormulas = true };

        long type1Small = PaymentCalculator.CalculateMonthlyRetainer(1, 50_000, 35, cfg);
        long type1Big = PaymentCalculator.CalculateMonthlyRetainer(1, 50_000, 80, cfg);
        Assert.True(type1Big > type1Small * 2, $"Esperado crescimento consistente com reputação: small={type1Small}, big={type1Big}");

        long type3Lvl1 = PaymentCalculator.CalculateMonthlyRetainer(3, 3, 70, cfg);
        long type3Lvl3 = PaymentCalculator.CalculateMonthlyRetainer(3, 5, 70, cfg);
        Assert.True(type3Lvl3 > type3Lvl1, $"Tipo 3 deve escalar mensalidade ao subir nível: lvl1={type3Lvl1}, lvl3={type3Lvl3}");

        // Tipo 2 com taxa efetiva transparente (0.20 * 13 = €2,60/torcedor)
        Assert.Equal(2.60, PaymentCalculator.GetEffectivePerFanEuro(13, cfg), precision: 4);
        Assert.Equal(2.60m, PaymentCalculator.GetEffectivePerFanEuroDecimal(13, cfg));
        Assert.Equal(0m, PaymentCalculator.GetEffectivePerFanEuroDecimal(0, cfg));
        Assert.Equal(104_000L, PaymentCalculator.CalculateMatchPayment(2, 13, 40_000, cfg));
    }

    [Fact]
    public void AdjustAttendanceForMatchSide_ReducesAwayAttendanceAndPreservesHome()
    {
        var cfg = new PaymentFormulasConfig { AwayAttendanceFactor = 0.15 };

        Assert.Equal(40_000, PaymentCalculator.AdjustAttendanceForMatchSide(40_000, "home_1", "home_1", "away_2", cfg));
        Assert.Equal(6_000, PaymentCalculator.AdjustAttendanceForMatchSide(40_000, "away_2", "home_1", "away_2", cfg));

        var homeOnlyCfg = new PaymentFormulasConfig { AwayAttendanceFactor = 0.0 };
        Assert.Equal(0, PaymentCalculator.AdjustAttendanceForMatchSide(40_000, "away_2", "home_1", "away_2", homeOnlyCfg));
    }
}
