namespace PMS.Domain.Common;

/// <summary>Rounding rules for stored money amounts.</summary>
public static class MoneyMath
{
    /// <summary>Currency rounding for every stored amount: 2 decimals, halves away from zero.</summary>
    public static decimal Round(decimal amount) => Math.Round(amount, DecimalPrecision.MoneyScale, MidpointRounding.AwayFromZero);

    /// <summary>Tax on a (tax-exclusive) net amount at <paramref name="ratePercent"/>.</summary>
    public static decimal Tax(decimal net, decimal ratePercent) => Round(net * ratePercent / 100m);
}
