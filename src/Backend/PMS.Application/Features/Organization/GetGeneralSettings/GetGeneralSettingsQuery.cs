using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.GetGeneralSettings;

/// <summary>The business's name, phone, currency and main time zone. Every role reads them (dates and money follow them).</summary>
[AnyAuthenticatedUser]
public record GetGeneralSettingsQuery : IRequest<GeneralSettingsDto>;
