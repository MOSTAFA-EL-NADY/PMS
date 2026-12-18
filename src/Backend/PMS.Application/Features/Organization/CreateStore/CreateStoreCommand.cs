using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Organization.CreateStore;

[RequiresPermission(Permissions.Admin.StoresManage)]
public record CreateStoreCommand(SaveStoreRequest Request) : IRequest<Guid>;
