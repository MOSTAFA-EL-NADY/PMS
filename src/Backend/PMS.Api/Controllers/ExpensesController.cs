using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Expenses.CreateExpense;
using PMS.Application.Features.Expenses.CreateRecurringExpense;
using PMS.Application.Features.Expenses.DeleteExpense;
using PMS.Application.Features.Expenses.DeleteRecurringExpense;
using PMS.Application.Features.Expenses.GenerateDueExpenses;
using PMS.Application.Features.Expenses.GetExpenseCategories;
using PMS.Application.Features.Expenses.GetExpenses;
using PMS.Application.Features.Expenses.GetExpenseTotals;
using PMS.Application.Features.Expenses.GetRecurringExpenses;
using PMS.Application.Features.Expenses.SetRecurringExpenseActive;
using PMS.Application.Features.Expenses.UpdateExpense;
using PMS.Application.Features.Expenses.UpdateRecurringExpense;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Controllers;

/// <summary>
/// Running costs of the business (rent, salaries…) — one-off and recurring. Reading the list or
/// totals first turns any due recurring dates into expenses. Dates are calendar days (yyyy-MM-dd),
/// both ends of a filter included. 404 <c>EXPENSE.*</c> / <c>STORE.NOT_FOUND</c>; 400 for bad input.
/// </summary>
[Authorize]
[ApiController]
[Route("api/expenses")]
public class ExpensesController : ControllerBase
{
    private readonly ISender _sender;

    public ExpensesController(ISender sender) => _sender = sender;

    /// <summary>Expenses, newest first.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<ExpenseDto>>>> List(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? storeId, [FromQuery] string? category,
        [FromQuery] string? search,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
    {
        await _sender.Send(new GenerateDueExpensesCommand(), ct);
        return Ok(ApiResponse<PagedResult<ExpenseDto>>.Ok(
            await _sender.Send(new GetExpensesQuery(from, to, storeId, category, search, page, pageSize), ct)));
    }

    /// <summary>Count and total of the expenses matching the same filters as the list.</summary>
    [HttpGet("totals")]
    public async Task<ActionResult<ApiResponse<ExpenseTotalsDto>>> Totals(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] Guid? storeId, [FromQuery] string? category,
        [FromQuery] string? search, CancellationToken ct)
    {
        await _sender.Send(new GenerateDueExpensesCommand(), ct);
        return Ok(ApiResponse<ExpenseTotalsDto>.Ok(await _sender.Send(new GetExpenseTotalsQuery(from, to, storeId, category, search), ct)));
    }

    /// <summary>Categories already used, A–Z (suggestions for the form).</summary>
    [HttpGet("categories")]
    public async Task<ActionResult<ApiResponse<PagedResult<string>>>> Categories(
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<string>>.Ok(await _sender.Send(new GetExpenseCategoriesQuery(page, pageSize), ct)));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ExpenseDto>>> Create([FromBody] SaveExpenseRequest request, CancellationToken ct)
        => Ok(ApiResponse<ExpenseDto>.Ok(await _sender.Send(new CreateExpenseCommand(request), ct)));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ExpenseDto>>> Update(Guid id, [FromBody] SaveExpenseRequest request, CancellationToken ct)
        => Ok(ApiResponse<ExpenseDto>.Ok(await _sender.Send(new UpdateExpenseCommand(id, request), ct)));

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
    {
        await _sender.Send(new DeleteExpenseCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(true));
    }

    // ---- recurring ----

    /// <summary>Recurring expenses, active first, with the next due date.</summary>
    [HttpGet("recurring")]
    public async Task<ActionResult<ApiResponse<PagedResult<RecurringExpenseDto>>>> ListRecurring(
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = Paging.DefaultPageSize, CancellationToken ct = default)
    {
        await _sender.Send(new GenerateDueExpensesCommand(), ct);
        return Ok(ApiResponse<PagedResult<RecurringExpenseDto>>.Ok(await _sender.Send(new GetRecurringExpensesQuery(page, pageSize), ct)));
    }

    /// <summary>Dates already due (a past start date) become expenses straight away.</summary>
    [HttpPost("recurring")]
    public async Task<ActionResult<ApiResponse<RecurringExpenseDto>>> CreateRecurring([FromBody] SaveRecurringExpenseRequest request, CancellationToken ct)
        => Ok(ApiResponse<RecurringExpenseDto>.Ok(await _sender.Send(new CreateRecurringExpenseCommand(request), ct)));

    /// <summary>Only future dates follow the change; expenses already created stay as they are.</summary>
    [HttpPut("recurring/{id:guid}")]
    public async Task<ActionResult<ApiResponse<RecurringExpenseDto>>> UpdateRecurring(Guid id, [FromBody] SaveRecurringExpenseRequest request, CancellationToken ct)
        => Ok(ApiResponse<RecurringExpenseDto>.Ok(await _sender.Send(new UpdateRecurringExpenseCommand(id, request), ct)));

    /// <summary>Pause (dates while paused are skipped) or resume.</summary>
    [HttpPut("recurring/{id:guid}/active")]
    public async Task<ActionResult<ApiResponse<RecurringExpenseDto>>> SetRecurringActive(Guid id, [FromBody] SetRecurringExpenseActiveRequest request, CancellationToken ct)
        => Ok(ApiResponse<RecurringExpenseDto>.Ok(await _sender.Send(new SetRecurringExpenseActiveCommand(id, request.IsActive), ct)));

    /// <summary>Stops it for good; the expenses it already created are kept.</summary>
    [HttpDelete("recurring/{id:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteRecurring(Guid id, CancellationToken ct)
    {
        await _sender.Send(new DeleteRecurringExpenseCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(true));
    }
}
