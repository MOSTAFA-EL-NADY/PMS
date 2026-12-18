using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Organization.UpdateStore;

[RequiresPermission(Permissions.Admin.StoresManage)]
public record UpdateStoreCommand(Guid Id, SaveStoreRequest Request) : IRequest<bool>;
