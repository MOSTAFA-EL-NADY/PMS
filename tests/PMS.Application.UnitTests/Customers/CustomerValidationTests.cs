using PMS.Application.Features.Customers.AdjustLoyaltyPoints;
using PMS.Application.Features.Customers.CreateCustomer;
using PMS.Application.Features.Customers.UpdateLoyaltySettings;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.UnitTests.Customers;

/// <summary>Everything decidable from the request alone is refused with a code before any handler runs.</summary>
public class CustomerValidationTests
{
    private static List<string> Codes(FluentValidation.Results.ValidationResult result)
        => result.Errors.Select(e => e.ErrorCode).ToList();

    private static List<string> Create(string name, string? phone, string? email)
        => Codes(new CreateCustomerCommandValidator().Validate(
            new CreateCustomerCommand(new SaveCustomerRequest { Name = name, Phone = phone, Email = email })));

    [Fact]
    public void Customer_WithAnArabicNameAndArabicIndicPhone_IsValid()
        => Assert.Empty(Create("منى عبد الرحمن", "٠١٠١٢٣٤٥٦٧٨", null));

    [Fact]
    public void Customer_WithEmailOnly_IsValid()
        => Assert.Empty(Create("Mona", null, "mona@example.test"));

    [Fact]
    public void Customer_NeedsAPhoneOrAnEmail()
        => Assert.Contains(ErrorCodes.Customer.ContactRequired, Create("Mona", " ", null));

    [Fact]
    public void Customer_PhoneWithoutDigits_IsRefused()
        => Assert.Contains(ErrorCodes.Customer.PhoneInvalid, Create("Mona", "call me", null));

    [Fact]
    public void Customer_NameAndEmailFormat_AreChecked()
    {
        // Built-in rules: the API maps them to VALIDATION.* codes (see ErrorContractTests).
        var result = new CreateCustomerCommandValidator().Validate(
            new CreateCustomerCommand(new SaveCustomerRequest { Name = "", Email = "not-an-email" }));
        Assert.Contains(result.Errors, e => e.PropertyName.EndsWith("Name"));
        Assert.Contains(result.Errors, e => e.PropertyName.EndsWith("Email"));
    }

    [Fact]
    public void Adjustment_OfZeroPoints_IsRefusedWithItsCode()
    {
        var result = new AdjustLoyaltyPointsCommandValidator().Validate(new AdjustLoyaltyPointsCommand(
            Guid.NewGuid(), Guid.NewGuid(), new AdjustLoyaltyPointsRequest { Points = 0, Note = "fix" }));
        Assert.Contains(ErrorCodes.Loyalty.AdjustmentZero, Codes(result));
    }

    [Theory]
    [InlineData(5, "", "Note")]
    [InlineData(2_000_000, "fix", "Points")]
    public void Adjustment_NeedsAReasonAndAReasonableAmount(int points, string note, string field)
    {
        var result = new AdjustLoyaltyPointsCommandValidator().Validate(new AdjustLoyaltyPointsCommand(
            Guid.NewGuid(), Guid.NewGuid(), new AdjustLoyaltyPointsRequest { Points = points, Note = note }));
        Assert.Contains(result.Errors, e => e.PropertyName.EndsWith(field));
    }

    [Fact]
    public void Adjustment_NegativeIsFine()
        => Assert.True(new AdjustLoyaltyPointsCommandValidator().Validate(new AdjustLoyaltyPointsCommand(
            Guid.NewGuid(), Guid.NewGuid(), new AdjustLoyaltyPointsRequest { Points = -50, Note = "تصحيح" })).IsValid);

    private static List<string> Settings(decimal amount, int silver, int gold, int platinum)
        => Codes(new UpdateLoyaltySettingsCommandValidator().Validate(new UpdateLoyaltySettingsCommand(new LoyaltySettingsDto
        {
            IsEnabled = true, AmountPerPoint = amount, SilverThreshold = silver, GoldThreshold = gold, PlatinumThreshold = platinum
        })));

    [Fact]
    public void Settings_Valid()
        => Assert.Empty(Settings(10m, 500, 2000, 5000));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(0.001)]
    public void Settings_AmountPerPoint_MustBeAPositiveAmount(decimal amount)
        => Assert.Contains(ErrorCodes.Loyalty.AmountPerPointInvalid, Settings(amount, 500, 2000, 5000));

    [Theory]
    [InlineData(0, 2000, 5000)]
    [InlineData(2000, 2000, 5000)]
    [InlineData(500, 6000, 5000)]
    public void Settings_ThresholdsMustRise(int silver, int gold, int platinum)
        => Assert.Contains(ErrorCodes.Loyalty.ThresholdsOrder, Settings(10m, silver, gold, platinum));
}
