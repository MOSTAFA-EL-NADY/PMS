using PMS.Application.Common.Subscriptions;
using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Diagnostics.ReportClientErrors;

/// <summary>
/// Writes errors the web app caught in the browser to the server log, so problems on a till are
/// seen without anyone opening its developer tools. Any signed-in user. Errors from before sign-in,
/// and while a temporary password waits to be changed, stay in the browser's console, so no
/// anonymous request can fill the log and the temporary-password rule stays as narrow as it is.
/// </summary>
[AnyAuthenticatedUser]
[AllowedWithoutSubscription]
public record ReportClientErrorsCommand(ReportClientErrorsRequest Request) : IRequest<int>;
