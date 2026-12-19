using PMS.Application.Features.Organization.CreateStore;
using PMS.Application.Features.Reporting.Common;
using PMS.Application.Features.Reporting.GetProductPerformance;
using PMS.Application.Features.Reporting.GetSalesSummary;
using PMS.Application.Features.Reporting.GetSalesTrend;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.UnitTests.Reporting;

/// <summary>Report periods, time zones, sorts and the margin / previous-period arithmetic.</summary>
public class ReportRulesTests
{
    private static readonly DateTime Start = new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void PreviousPeriod_IsTheSameLengthJustBefore()
    {
        var (from, to) = ReportMath.PreviousPeriod(Start, Start.AddDays(7));
        Assert.Equal((Start.AddDays(-7), Start), (from, to));
    }

    [Theory]
    [InlineData(239.99, 399.99, 59.9990)]
    [InlineData(-10, 100, -10.00)]
    [InlineData(1, 3, 33.3333)]
    [InlineData(49.545206, 100, 49.5452)]   // one rounding only: shown as 49.5 %, not 49.6 %
    public void MarginPercent_IsProfitOverNetSales(decimal profit, decimal netSales, decimal expected)
        => Assert.Equal(expected, ReportMath.MarginPercent(profit, netSales));

    [Fact]
    public void MarginPercent_IsNullWithoutSales() => Assert.Null(ReportMath.MarginPercent(5, 0));

    [Fact]
    public void Period_MustEndAfterItStarts()
    {
        var result = new GetSalesSummaryQueryValidator().Validate(new GetSalesSummaryQuery(Start, Start, null));
        Assert.Equal(ErrorCodes.Report.InvalidRange, Assert.Single(result.Errors).ErrorCode);
    }

    [Fact]
    public void Period_IsAtMostTheLimit()
    {
        var validator = new GetSalesSummaryQueryValidator();
        Assert.True(validator.Validate(new GetSalesSummaryQuery(Start, Start.AddDays(ReportLimits.MaxRangeDays), null)).IsValid);

        var result = validator.Validate(new GetSalesSummaryQuery(Start, Start.AddDays(ReportLimits.MaxRangeDays + 1), null));
        Assert.Equal(ErrorCodes.Report.RangeTooLong, Assert.Single(result.Errors).ErrorCode);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("Africa/Cairo", true)]
    [InlineData(" Asia/Riyadh ", true)]
    [InlineData("UTC", true)]
    [InlineData("Mars/Base", false)]
    [InlineData("Egypt Standard Time", false)]   // a Windows id: PostgreSQL wouldn't know it
    public void TimeZone_MustBeAKnownIanaId(string? timeZone, bool valid)
    {
        Assert.Equal(valid, TimeZones.IsKnown(timeZone));
        var result = new CreateStoreCommandValidator().Validate(new CreateStoreCommand(new SaveStoreRequest { Name = "X", TimeZone = timeZone }));
        // No zone on a new branch is fine: it takes the business's main zone.
        Assert.Equal(valid || timeZone is null, result.IsValid);
        if (!valid && timeZone is not null) Assert.Equal(ErrorCodes.Common.InvalidTimeZone, Assert.Single(result.Errors).ErrorCode);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("netSales", true)]
    [InlineData("margin", true)]
    [InlineData("colour", false)]
    public void ProductSort_MustBeACode(string? sort, bool valid)
    {
        var result = new GetProductPerformanceQueryValidator()
            .Validate(new GetProductPerformanceQuery(Start, Start.AddDays(1), null, sort, 1, 25));
        Assert.Equal(valid, result.IsValid);
    }
}
