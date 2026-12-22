using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Expenses.GenerateDueExpenses;
using PMS.Application.Features.Reporting.Common;
using PMS.Application.Features.Reporting.GetCashierReport;
using PMS.Application.Features.Reporting.GetCashierReportTotals;
using PMS.Application.Features.Reporting.GetCategorySales;
using PMS.Application.Features.Reporting.GetCostChanges;
using PMS.Application.Features.Reporting.GetInventoryValuation;
using PMS.Application.Features.Reporting.GetInventoryValuationTotals;
using PMS.Application.Features.Reporting.GetProductPerformance;
using PMS.Application.Features.Reporting.GetProfitReport;
using PMS.Application.Features.Reporting.GetSalesSummary;
using PMS.Application.Features.Reporting.GetSalesTrend;
using PMS.Application.Features.Reporting.GetSlowMovers;
using PMS.Application.Features.Reporting.GetSlowMoversBulk;
using PMS.Application.Features.Reporting.GetInventoryValuationBulk;
using PMS.Application.Features.Reporting.GetStoreSales;
using PMS.Application.Features.Reporting.GetSupplierAging;
using PMS.Application.Features.Reporting.GetSupplierReport;
using PMS.Application.Features.Reporting.GetSupplierReportTotals;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

/// <summary>
/// Read-only sales and stock reports. <c>from</c>/<c>to</c> are UTC instants of the range
/// [from, to) the UI works out from the business's calendar days (core/time/zoned-date.ts); <c>storeId</c> omitted = every store.
/// Sales exclude voids; returns count on their own date and store; money is tax-exclusive.
/// 400 <c>REPORT.*</c> for a bad range or sort. Days are the branch's (or the main) time zone's, decided on the server.
/// </summary>
[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ReportController : ControllerBase
{
    private readonly ISender _sender;

    public ReportController(ISender sender) => _sender = sender;

    /// <summary>Totals of the range and of the same length before it, plus takings per payment method.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<SalesSummaryDto>>> Summary(
        [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] Guid? storeId, CancellationToken ct)
        => Ok(ApiResponse<SalesSummaryDto>.Ok(await _sender.Send(new GetSalesSummaryQuery(from, to, storeId), ct)));

    /// <summary>
    /// Profit and loss: net sales − cost of goods = gross profit; − expenses = net profit, next to the
    /// previous period. Expense days are counted in the branch's time zone (the main zone for all branches). With a store, only its own expenses.
    /// </summary>
    [HttpGet("profit")]
    public async Task<ActionResult<ApiResponse<ProfitReportDto>>> Profit(
        [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] Guid? storeId,
        CancellationToken ct)
    {
        await _sender.Send(new GenerateDueExpensesCommand(), ct);
        return Ok(ApiResponse<ProfitReportDto>.Ok(await _sender.Send(new GetProfitReportQuery(from, to, storeId), ct)));
    }

    /// <summary>Net sales and sale count per day, days counted in the branch's time zone (the main zone for all branches).</summary>
    [HttpGet("sales-trend")]
    public async Task<ActionResult<ApiResponse<SalesTrendDto>>> SalesTrend(
        [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] Guid? storeId,
        CancellationToken ct)
        => Ok(ApiResponse<SalesTrendDto>.Ok(await _sender.Send(new GetSalesTrendQuery(from, to, storeId), ct)));

    /// <summary>Net sales, units and gross profit per category, biggest first.</summary>
    [HttpGet("categories")]
    public async Task<ActionResult<ApiResponse<PagedResult<CategorySalesDto>>>> Categories(
        [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] Guid? storeId,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.ReportPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<CategorySalesDto>>.Ok(
            await _sender.Send(new GetCategorySalesQuery(from, to, storeId, page, pageSize), ct)));

    /// <summary>Sales per store, biggest first.</summary>
    [HttpGet("stores")]
    public async Task<ActionResult<ApiResponse<PagedResult<StoreSalesDto>>>> Stores(
        [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] Guid? storeId,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.ReportPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<StoreSalesDto>>.Ok(
            await _sender.Send(new GetStoreSalesQuery(from, to, storeId, page, pageSize), ct)));

    /// <summary>
    /// Per cashier: sales, discounts, returns, money taken by tender, collections, cash expected in the
    /// drawer, still owed, voids — highest net sales first. Without <c>sales.view.all</c>, the caller only.
    /// </summary>
    [HttpGet("cashiers")]
    public async Task<ActionResult<ApiResponse<PagedResult<CashierReportRowDto>>>> Cashiers(
        [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] Guid? storeId,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.ReportPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<CashierReportRowDto>>.Ok(
            await _sender.Send(new GetCashierReportQuery(from, to, storeId, page, pageSize), ct)));

    /// <summary>The cashier report's figures over every cashier of the period.</summary>
    [HttpGet("cashiers/totals")]
    public async Task<ActionResult<ApiResponse<CashierReportTotalsDto>>> CashierTotals(
        [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] Guid? storeId, CancellationToken ct)
        => Ok(ApiResponse<CashierReportTotalsDto>.Ok(await _sender.Send(new GetCashierReportTotalsQuery(from, to, storeId), ct)));

    /// <summary>Per item: units, net sales, cost, margin. <c>sort</c>: netSales (default) / quantity / profit / margin.</summary>
    [HttpGet("products")]
    public async Task<ActionResult<ApiResponse<PagedResult<ProductPerformanceDto>>>> Products(
        [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] Guid? storeId, [FromQuery] string? sort,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.ReportPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<ProductPerformanceDto>>.Ok(
            await _sender.Send(new GetProductPerformanceQuery(from, to, storeId, sort, page, pageSize), ct)));

    /// <summary>Stock on hand per item, valued at today's cost and selling price.</summary>
    [HttpGet("inventory-valuation")]
    public async Task<ActionResult<ApiResponse<PagedResult<InventoryValuationRowDto>>>> InventoryValuation(
        [FromQuery] Guid? storeId,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.ReportPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<InventoryValuationRowDto>>.Ok(
            await _sender.Send(new GetInventoryValuationQuery(storeId, page, pageSize), ct)));

    /// <summary>Every row of the stock valuation in bulk pages (the export): <c>cursor</c> from the previous page's <c>next</c>.</summary>
    [HttpGet("inventory-valuation/bulk")]
    public async Task<ActionResult<ApiResponse<CursorPage<InventoryValuationRowDto>>>> InventoryValuationBulk(
        [FromQuery] Guid? storeId, [FromQuery] string? cursor,
        [FromQuery] int limit = Paging.MaxBulkPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<CursorPage<InventoryValuationRowDto>>.Ok(
            await _sender.Send(new GetInventoryValuationBulkQuery(storeId, cursor, limit), ct)));

    /// <summary>What all the stock on hand is worth.</summary>
    [HttpGet("inventory-valuation/totals")]
    public async Task<ActionResult<ApiResponse<InventoryValuationTotalsDto>>> InventoryValuationTotals(
        [FromQuery] Guid? storeId, CancellationToken ct)
        => Ok(ApiResponse<InventoryValuationTotalsDto>.Ok(await _sender.Send(new GetInventoryValuationTotalsQuery(storeId), ct)));

    /// <summary>Items in stock not sold in the last <c>days</c> days.</summary>
    [HttpGet("slow-movers")]
    public async Task<ActionResult<ApiResponse<PagedResult<SlowMoverDto>>>> SlowMovers(
        [FromQuery] Guid? storeId, [FromQuery] int days = ReportLimits.DefaultSlowMoverDays,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.ReportPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<SlowMoverDto>>.Ok(
            await _sender.Send(new GetSlowMoversQuery(storeId, days, page, pageSize), ct)));

    /// <summary>Every slow mover in bulk pages (the export): <c>cursor</c> from the previous page's <c>next</c>.</summary>
    [HttpGet("slow-movers/bulk")]
    public async Task<ActionResult<ApiResponse<CursorPage<SlowMoverDto>>>> SlowMoversBulk(
        [FromQuery] Guid? storeId, [FromQuery] int days = ReportLimits.DefaultSlowMoverDays, [FromQuery] string? cursor = null,
        [FromQuery] int limit = Paging.MaxBulkPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<CursorPage<SlowMoverDto>>.Ok(
            await _sender.Send(new GetSlowMoversBulkQuery(storeId, days, cursor, limit), ct)));

    // ---- suppliers ----

    /// <summary>Per supplier: deliveries, units and value received, paid (payment days in the branch's time zone), owed now, delivery time, on time.</summary>
    [HttpGet("suppliers")]
    public async Task<ActionResult<ApiResponse<PagedResult<SupplierReportRowDto>>>> Suppliers(
        [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] Guid? storeId,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.ReportPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<SupplierReportRowDto>>.Ok(
            await _sender.Send(new GetSupplierReportQuery(from, to, storeId, page, pageSize), ct)));

    /// <summary>Received and paid in the period; owed now and its age, every supplier.</summary>
    [HttpGet("suppliers/totals")]
    public async Task<ActionResult<ApiResponse<SupplierReportTotalsDto>>> SupplierTotals(
        [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] Guid? storeId, CancellationToken ct)
        => Ok(ApiResponse<SupplierReportTotalsDto>.Ok(await _sender.Send(new GetSupplierReportTotalsQuery(from, to, storeId), ct)));

    /// <summary>Owed now per supplier by days since the goods arrived (0–30 / 31–60 / 61–90 / 90+, not delivered yet apart).</summary>
    [HttpGet("suppliers/aging")]
    public async Task<ActionResult<ApiResponse<PagedResult<SupplierAgingRowDto>>>> SupplierAging(
        [FromQuery] Guid? storeId,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.ReportPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<SupplierAgingRowDto>>.Ok(
            await _sender.Send(new GetSupplierAgingQuery(storeId, page, pageSize), ct)));

    /// <summary>Deliveries whose unit cost differs from the item's previous delivery (any supplier), biggest change first.</summary>
    [HttpGet("cost-changes")]
    public async Task<ActionResult<ApiResponse<PagedResult<CostChangeDto>>>> CostChanges(
        [FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] Guid? storeId,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.ReportPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<CostChangeDto>>.Ok(
            await _sender.Send(new GetCostChangesQuery(from, to, storeId, page, pageSize), ct)));
}
