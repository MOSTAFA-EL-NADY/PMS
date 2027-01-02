using MediatR;
using PMS.Admin.Application.Features.Stats.Common;
using PMS.Admin.Application.Features.Tenants.GetTenantStats;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Admin.Application.Common.Tenants;
using PMS.Admin.Application.Features.Subscriptions.ChangeTenantSubscription;
using PMS.Admin.Application.Features.Subscriptions.ExtendSubscription;
using PMS.Admin.Application.Features.Subscriptions.StartTrial;
using PMS.Admin.Application.Features.Tenants.AddTenantNote;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Admin.Application.Features.Tenants.GetTenant;
using PMS.Admin.Application.Features.Tenants.GetTenantEvents;
using PMS.Admin.Application.Features.Tenants.GetTenantNotes;
using PMS.Admin.Application.Features.Tenants.GetTenants;
using PMS.Admin.Application.Features.Tenants.ResumeTenant;
using PMS.Admin.Application.Features.Tenants.SuspendTenant;
using PMS.Admin.Application.Features.Users.Common;
using PMS.Admin.Application.Features.Users.GetTenantUsers;
using PMS.Admin.Application.Features.Users.SendTenantUserPasswordLink;
using PMS.Admin.Application.Features.Users.SetTenantUserActive;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Api.Controllers;

/// <summary>The shops (tenants): the list, one shop, suspending it, its users, its timeline and notes.</summary>
[ApiController]
[Authorize]
[Route("api/tenants")]
public sealed class TenantsController : ControllerBase
{
    private readonly ISender _sender;

    public TenantsController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<TenantListItemDto>>>> List(
        [FromQuery] string? search, [FromQuery] string? state, [FromQuery] string? sort, [FromQuery] string? subscription,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = AdminLimits.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<TenantListItemDto>>.Ok(await _sender.Send(new GetTenantsQuery(search, state, sort, subscription, page, pageSize), ct)));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<TenantDetailDto>>> Get(Guid id, CancellationToken ct)
        => Ok(ApiResponse<TenantDetailDto>.Ok(await _sender.Send(new GetTenantQuery(id), ct)));

    [HttpPost("{id:guid}/suspend")]
    public async Task<ActionResult<ApiResponse<TenantDetailDto>>> Suspend(Guid id, [FromBody] SuspendTenantRequest body, CancellationToken ct)
        => Ok(ApiResponse<TenantDetailDto>.Ok(await _sender.Send(new SuspendTenantCommand(id, body.ReasonCode, body.Note), ct)));

    [HttpPost("{id:guid}/resume")]
    public async Task<ActionResult<ApiResponse<TenantDetailDto>>> Resume(Guid id, [FromBody] NoteRequest body, CancellationToken ct)
        => Ok(ApiResponse<TenantDetailDto>.Ok(await _sender.Send(new ResumeTenantCommand(id, body.Note), ct)));

    /// <summary>Moves the shop to another plan or billing cycle (the dates stay).</summary>
    [HttpPut("{id:guid}/subscription")]
    public async Task<ActionResult<ApiResponse<TenantDetailDto>>> ChangeSubscription(Guid id, [FromBody] ChangeSubscriptionRequest body, CancellationToken ct)
        => Ok(ApiResponse<TenantDetailDto>.Ok(await _sender.Send(new ChangeTenantSubscriptionCommand(id, body.PlanId, body.Cycle, body.Note), ct)));

    /// <summary>Sets when the paid period ends: <c>months</c> more, or to the end of <c>until</c> (a day in the shop's time zone).</summary>
    [HttpPost("{id:guid}/extend")]
    public async Task<ActionResult<ApiResponse<TenantDetailDto>>> Extend(Guid id, [FromBody] ExtendRequest body, CancellationToken ct)
        => Ok(ApiResponse<TenantDetailDto>.Ok(await _sender.Send(new ExtendSubscriptionCommand(id, body.Months, body.Until, body.Note), ct)));

    /// <summary>A new free trial of <c>days</c> days from now.</summary>
    [HttpPost("{id:guid}/trial")]
    public async Task<ActionResult<ApiResponse<TenantDetailDto>>> Trial(Guid id, [FromBody] TrialRequest body, CancellationToken ct)
        => Ok(ApiResponse<TenantDetailDto>.Ok(await _sender.Send(new StartTrialCommand(id, body.Days, body.Note), ct)));

    [HttpGet("{id:guid}/stats")]
    public async Task<ActionResult<ApiResponse<TenantStatsDto>>> Stats(Guid id, [FromQuery] int days = StatsRules.DefaultDays, CancellationToken ct = default)
        => Ok(ApiResponse<TenantStatsDto>.Ok(await _sender.Send(new GetTenantStatsQuery(id, days), ct)));

    [HttpGet("{id:guid}/events")]
    public async Task<ActionResult<ApiResponse<PagedResult<TenantEventDto>>>> Events(Guid id,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = AdminLimits.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<TenantEventDto>>.Ok(await _sender.Send(new GetTenantEventsQuery(id, page, pageSize), ct)));

    [HttpGet("{id:guid}/notes")]
    public async Task<ActionResult<ApiResponse<PagedResult<TenantNoteDto>>>> Notes(Guid id,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = AdminLimits.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<TenantNoteDto>>.Ok(await _sender.Send(new GetTenantNotesQuery(id, page, pageSize), ct)));

    [HttpPost("{id:guid}/notes")]
    public async Task<ActionResult<ApiResponse<TenantNoteDto>>> AddNote(Guid id, [FromBody] AddNoteRequest body, CancellationToken ct)
        => Ok(ApiResponse<TenantNoteDto>.Ok(await _sender.Send(new AddTenantNoteCommand(id, body.Text), ct)));

    [HttpGet("{id:guid}/users")]
    public async Task<ActionResult<ApiResponse<PagedResult<TenantUserDto>>>> Users(Guid id, [FromQuery] string? search,
        [FromQuery] int page = Paging.FirstPage, [FromQuery] int pageSize = AdminLimits.DefaultPageSize, CancellationToken ct = default)
        => Ok(ApiResponse<PagedResult<TenantUserDto>>.Ok(await _sender.Send(new GetTenantUsersQuery(id, search, page, pageSize), ct)));

    [HttpPost("{id:guid}/users/{userId:guid}/disable")]
    public async Task<ActionResult<ApiResponse<TenantUserDto>>> DisableUser(Guid id, Guid userId, CancellationToken ct)
        => Ok(ApiResponse<TenantUserDto>.Ok(await _sender.Send(new SetTenantUserActiveCommand(id, userId, false), ct)));

    [HttpPost("{id:guid}/users/{userId:guid}/enable")]
    public async Task<ActionResult<ApiResponse<TenantUserDto>>> EnableUser(Guid id, Guid userId, CancellationToken ct)
        => Ok(ApiResponse<TenantUserDto>.Ok(await _sender.Send(new SetTenantUserActiveCommand(id, userId, true), ct)));

    [HttpPost("{id:guid}/users/{userId:guid}/send-reset")]
    public async Task<ActionResult<ApiResponse<bool>>> SendPasswordLink(Guid id, Guid userId, CancellationToken ct)
    {
        await _sender.Send(new SendTenantUserPasswordLinkCommand(id, userId), ct);
        return Ok(ApiResponse<bool>.Ok(true));
    }
}

public sealed record SuspendTenantRequest(string ReasonCode, string? Note);
public sealed record NoteRequest(string? Note);
public sealed record AddNoteRequest(string Text);
public sealed record ChangeSubscriptionRequest(Guid PlanId, string Cycle, string? Note);
public sealed record ExtendRequest(int? Months, DateOnly? Until, string? Note);
public sealed record TrialRequest(int Days, string? Note);
