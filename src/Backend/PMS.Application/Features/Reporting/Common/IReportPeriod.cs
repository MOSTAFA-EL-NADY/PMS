namespace PMS.Application.Features.Reporting.Common;

/// <summary>
/// The range a sales report covers: [<see cref="From"/>, <see cref="To"/>) as UTC instants. The UI
/// works out the instants from the user's local dates. <see cref="StoreId"/> null = every store.
/// </summary>
public interface IReportPeriod
{
    DateTime From { get; }
    DateTime To { get; }
    Guid? StoreId { get; }
}
