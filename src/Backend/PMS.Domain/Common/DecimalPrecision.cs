namespace PMS.Domain.Common;

/// <summary>
/// Precision/scale of every decimal column, and the rounding scale money math uses. Rounded
/// amounts (totals, payments, tax) keep <see cref="MoneyScale"/> decimals; unit prices and costs
/// keep <see cref="PriceScale"/>; rates keep <see cref="RateScale"/>.
/// </summary>
public static class DecimalPrecision
{
    public const int AmountDigits = 18;
    public const int MoneyScale = 2;
    public const int PriceScale = 4;
    /// <summary>The largest amount a money column (<see cref="AmountDigits"/>, <see cref="MoneyScale"/>) holds.</summary>
    public const decimal MaxMoney = 9_999_999_999_999_999.99m;

    public const int RateDigits = 7;
    public const int RateScale = 4;
}
