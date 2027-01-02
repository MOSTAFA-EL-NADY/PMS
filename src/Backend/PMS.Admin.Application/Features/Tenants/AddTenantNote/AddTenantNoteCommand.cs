using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Tenants.Common;

namespace PMS.Admin.Application.Features.Tenants.AddTenantNote;

/// <summary>Adds an admin's note to a shop (for the admins only). Notes are kept, never edited.</summary>
[PlatformAdminOnly]
public sealed record AddTenantNoteCommand(Guid TenantId, string Text) : IRequest<TenantNoteDto>;
