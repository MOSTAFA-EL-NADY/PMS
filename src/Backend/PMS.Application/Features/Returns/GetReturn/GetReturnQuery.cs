using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Returns.GetReturn;

/// <summary>One return with its lines; null when it doesn't exist (for this tenant).</summary>
public record GetReturnQuery(Guid Id) : IRequest<ReturnDto?>;
