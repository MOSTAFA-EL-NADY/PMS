using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.Queries;

public record GetProductMediaQuery(Guid ProductId) : IRequest<List<ProductMediaDto>>;
