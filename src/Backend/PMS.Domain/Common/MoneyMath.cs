namespace PMS.Domain.Common;

/// <summary>Rounding rules for stored money amounts.</summary>
public static class MoneyMath
{
    /// <summary>Currency rounding for every stored amount: 2 decimals, halves away from zero.</summary>
    public static decimal Round(decimal amount) => Math.Round(amount, DecimalPrecision.MoneyScale, MidpointRounding.AwayFromZero);

    /// <summary>Tax on a (tax-exclusive) net amount at <paramref name="ratePercent"/>.</summary>
    public static decimal Tax(decimal net, decimal ratePercent) => Round(net * ratePercent / 100m);

    /// <summary>Smallest amount of the currency (one cent at 2 decimals).</summary>
    public static readonly decimal Unit = Pow10(-DecimalPrecision.MoneyScale);

    /// <summary>Weights are compared at price precision (4 decimals), as whole numbers.</summary>
    private static readonly decimal WeightScale = Pow10(DecimalPrecision.PriceScale);

    /// <summary>
    /// Splits <paramref name="amount"/> (already rounded) across <paramref name="weights"/> in proportion,
    /// so the shares add up to it exactly: each share is rounded down to the cent, then the cents left
    /// over go to the largest remainders (ties: earliest index). Zero weights get nothing. Done in whole
    /// numbers (cents × weight units), so the POS's copy (pricing-engine.ts) gets the very same cents.
    /// </summary>
    public static decimal[] Allocate(decimal amount, IReadOnlyList<decimal> weights)
    {
        var shares = new decimal[weights.Count];
        var cents = Math.Round(amount / Unit);
        var units = weights.Select(w => Math.Max(0, Math.Round(w * WeightScale))).ToArray();
        var total = units.Sum();
        if (cents <= 0 || total <= 0) return shares;

        var quotients = new decimal[units.Length];
        var remainders = new decimal[units.Length];
        for (var i = 0; i < units.Length; i++)
        {
            var product = cents * units[i];
            remainders[i] = product % total;
            quotients[i] = (product - remainders[i]) / total;
        }

        var left = cents - quotients.Sum();
        foreach (var i in Enumerable.Range(0, units.Length)
                     .Where(i => units[i] > 0)
                     .OrderByDescending(i => remainders[i]).ThenBy(i => i)
                     .Take((int)left))
            quotients[i] += 1;

        for (var i = 0; i < units.Length; i++) shares[i] = quotients[i] * Unit;
        return shares;
    }

    private static decimal Pow10(int exponent)
    {
        var value = 1m;
        for (var i = 0; i < Math.Abs(exponent); i++) value = exponent > 0 ? value * 10 : value / 10;
        return value;
    }
}
