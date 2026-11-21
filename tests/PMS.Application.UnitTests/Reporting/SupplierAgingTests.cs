using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.UnitTests.Reporting;

/// <summary>Owed-by-age buckets: days since the goods arrived, "not delivered yet" apart, credits ignored.</summary>
public class SupplierAgingTests
{
    private static readonly DateOnly Today = new(2026, 11, 21);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(30, 0)]
    [InlineData(31, 1)]
    [InlineData(60, 1)]
    [InlineData(61, 2)]
    [InlineData(90, 2)]
    [InlineData(91, 3)]
    [InlineData(400, 3)]
    public void Amount_lands_in_the_bucket_of_its_age(int daysAgo, int bucket)
    {
        var aging = new OwedAgingDto();
        SupplierFacts.AddTo(aging, 100, Today.AddDays(-daysAgo), Today);
        Assert.Equal(100, new[] { aging.Days0To30, aging.Days31To60, aging.Days61To90, aging.Over90 }[bucket]);
        Assert.Equal((100m, 0m), (aging.Total, aging.NotDelivered));
    }

    [Fact]
    public void Nothing_delivered_yet_has_its_own_column_and_credits_are_left_out()
    {
        var aging = new OwedAgingDto();
        SupplierFacts.AddTo(aging, 200, null, Today);
        SupplierFacts.AddTo(aging, -50, Today, Today);       // overpaid order: no debt to age
        SupplierFacts.AddTo(aging, 0, Today, Today);
        Assert.Equal((200m, 200m, 0m), (aging.NotDelivered, aging.Total, aging.Days0To30));
    }
}
