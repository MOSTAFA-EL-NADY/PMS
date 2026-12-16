using PMS.Application.Features.SalesAndPos.Common;
using PMS.Application.Features.SalesAndPos.SyncOfflineSales;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.UnitTests.Customers;

/// <summary>Points as a tender: their value, what they earn, the tier, and the request rules.</summary>
public class PointsRedemptionRulesTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]   // loyalty itself switched off
    public void CanRedeem_NeedsLoyaltyAndRedemption(bool loyalty, bool redemption, bool expected)
        => Assert.Equal(expected, new LoyaltySettings { IsEnabled = loyalty, RedemptionEnabled = redemption }.CanRedeem);

    [Theory]
    [InlineData(100, 0.5, 50.00)]
    [InlineData(3, 0.3333, 1.00)]     // 0.9999 rounds to the cent
    [InlineData(1, 0.005, 0.01)]      // half a cent rounds away from zero
    public void ValueOf_IsRoundedToTheCent(int points, double pointValue, double expected)
        => Assert.Equal((decimal)expected, new LoyaltySettings { PointValue = (decimal)pointValue }.ValueOf(points));

    [Fact]
    public void PointsPayment_RecordsPointsAndValue_AndEarnsNothing()
    {
        var order = new SalesOrder();
        var payment = order.AddPointsPayment(3, 0.3333m, DateTime.UtcNow);
        order.AddPayment(PaymentMethod.Cash, 20m, 50m, null, DateTime.UtcNow);
        Assert.Equal((PaymentMethod.Points, 1.00m, (int?)3, (decimal?)0.3333m, (decimal?)null),
            (payment.Method, payment.Amount, payment.Points, payment.PointValue, payment.TenderedAmount));
        Assert.Equal(1.00m, order.PaidInPoints);
    }

    [Theory]
    [InlineData(LoyaltyTransactionType.Earn, true)]
    [InlineData(LoyaltyTransactionType.ReturnReversal, true)]
    [InlineData(LoyaltyTransactionType.VoidReversal, true)]
    [InlineData(LoyaltyTransactionType.Adjustment, false)]
    [InlineData(LoyaltyTransactionType.Redeem, false)]          // spending points never lowers the tier
    [InlineData(LoyaltyTransactionType.RedeemReversal, false)]
    public void OnlySalesMoveTheTier(LoyaltyTransactionType type, bool expected)
        => Assert.Equal(expected, LoyaltyTransaction.CountsTowardTier(type));

    [Theory]
    [InlineData("points", 100, null, null)]
    [InlineData("points", null, null, ErrorCodes.Payment.PointsInvalid)]
    [InlineData("points", 0, null, ErrorCodes.Payment.PointsInvalid)]
    [InlineData("points", 100, "REF-1", ErrorCodes.Payment.PointsInvalid)]
    [InlineData("card", 100, null, ErrorCodes.Payment.PointsInvalid)]
    [InlineData("card", null, "REF-1", null)]
    public void PaymentValidator_PointsRules(string method, int? points, string? reference, string? code)
    {
        var result = new PaymentRequestValidator().Validate(new CheckoutPaymentRequest { Method = method, Amount = 10, Points = points, Reference = reference });
        if (code is null) Assert.True(result.IsValid, string.Join(", ", result.Errors));
        else Assert.Contains(result.Errors, e => e.ErrorCode == code);
    }

    [Fact]
    public void OfflineSync_RefusesPoints()
    {
        var sale = new OfflineSaleRequest
        {
            Id = Guid.CreateVersion7(), StoreId = Guid.NewGuid(), TransactionDateTime = DateTime.UtcNow,
            Lines = { new OfflineSaleLineRequest { VariantId = Guid.NewGuid(), Quantity = 1, UnitPrice = 10 } },
            Payments = { new CheckoutPaymentRequest { Method = "points", Points = 20, Amount = 10 } }
        };
        var result = new SyncOfflineSalesCommandValidator().Validate(new SyncOfflineSalesCommand(Guid.NewGuid(), new SyncOfflineSalesRequest { Sales = [sale] }));
        Assert.Contains(result.Errors, e => e.ErrorCode == ErrorCodes.Payment.PointsOffline);
    }
}
