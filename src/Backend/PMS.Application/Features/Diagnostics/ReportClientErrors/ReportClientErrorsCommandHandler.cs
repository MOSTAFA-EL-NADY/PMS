using MediatR;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Logging;

namespace PMS.Application.Features.Diagnostics.ReportClientErrors;

/// <summary>
/// One warning per browser error. The request's own context (tenant, user, correlation id) is on
/// every line already; the error's route, language, browser and the reference of the failed API
/// call before it are added as properties. Returns how many were logged.
/// </summary>
public class ReportClientErrorsCommandHandler : IRequestHandler<ReportClientErrorsCommand, int>
{
    private readonly ILogger<ReportClientErrorsCommandHandler> _logger;

    public ReportClientErrorsCommandHandler(ILogger<ReportClientErrorsCommandHandler> logger) => _logger = logger;

    public Task<int> Handle(ReportClientErrorsCommand command, CancellationToken cancellationToken)
    {
        foreach (var error in command.Request.Errors)
        {
            _logger.LogWarning(
                "Browser error on {ClientRoute}: {ClientMessage} (x{ClientCount}, ref {ClientReference}, {ClientLanguage}, {ClientUserAgent}, at {ClientOccurredAt})\n{ClientStack}",
                LogText.Clean(error.Route), LogText.Clean(error.Message), error.Count, LogText.Clean(error.Reference),
                LogText.Clean(error.Language), LogText.Clean(error.UserAgent), error.OccurredAt,
                LogText.Clean(error.Stack, keepLineBreaks: true));
        }
        return Task.FromResult(command.Request.Errors.Count);
    }
}
