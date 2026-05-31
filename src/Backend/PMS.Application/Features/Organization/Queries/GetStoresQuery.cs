using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.Queries;

public record GetStoresQuery : IRequest<List<StoreDto>>;
