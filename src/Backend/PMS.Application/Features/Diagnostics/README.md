# Diagnostics

Takes the errors the web app caught in the browser and writes them to the server log, next to the API's own lines. That way a problem on a till shows up in the log files or in Seq without anyone opening the browser's developer tools. The browser collects errors (`src/Frontend/src/app/core/logging/global-error-handler.ts`), folds repeats into one entry with a count, and sends them in batches (`client-log.service.ts`). This module only validates a batch and logs one Warning per error. It stores nothing in the database. Part of the logging work (plan `docs/logging-plan.md`, PR #69); the log pipeline itself (Serilog, correlation ids, request context) lives in `PMS.Api/Logging/`.

## Endpoints

Controller: `Api/Controllers/ClientLogsController.cs` (`api/client-logs`).

| Method | Route | Request | Permission | Returns |
|---|---|---|---|---|
| POST | `/api/client-logs` | `ReportClientErrorsCommand` (`ReportClientErrorsRequest { errors: ClientErrorDto[] }`) | `[AnyAuthenticatedUser]`, plus rate limit `client-logs` | `int`, the number of errors logged |

Each `ClientErrorDto` has these fields:
- `message` (required)
- `stack`
- `route`, without the query string
- `language` (`en` / `ar`)
- `userAgent`
- `reference`: the correlation id of the last failed API call before the error
- `count`: repeats since the last report
- `occurredAt`: the browser's clock, UTC

Form values, URL queries and tokens are never sent.

## Use cases

- `ReportClientErrors` — validates the batch and writes one `LogWarning` per error ("Browser error on {ClientRoute}: {ClientMessage} (x{ClientCount}, ref {ClientReference}, {ClientLanguage}, {ClientUserAgent}, at {ClientOccurredAt})" followed by the stack). Every text field first goes through `Common/Logging/LogText.Clean`. The request's own context (`CorrelationId`, `TenantId`, `UserId`, `Role`) is already on the line, added by `RequestLogContextMiddleware`. No transaction and no database access.

## Tables

None. Output goes to the configured Serilog sinks:
- the console
- the rolling compact-JSON file `Diagnostics:FilePath` (default `App_Data/logs/pms-YYYYMMDD.json`, kept 30 days, 50 MB per file)
- Seq, when `Diagnostics:SeqUrl` is set

## Business rules

| Rule | Error code | Where |
|---|---|---|
| Only a signed-in user can report. Without a token the answer is 401, before MediatR runs. | 401 (`[Authorize]` on the controller) | Controller / authentication |
| A user still on a temporary password can't report: the request is refused like everything else except changing the password. Errors from before sign-in and from that state stay in the browser console, so no anonymous caller can fill the log. | `AUTH.PASSWORD_CHANGE_REQUIRED` (403) | `Common/Security/AuthorizationBehavior` |
| A batch has at least one error and at most `LogLimits.ClientErrorsPerBatch` = 20 | `VALIDATION.REQUIRED` / `VALIDATION.LESS_THAN_OR_EQUAL` | Validator |
| `message` required, max 1000 characters; `stack` max 4000; `route` max 200; `userAgent` max 300; `language` max 10; `reference` max 64 | `VALIDATION.REQUIRED` / `VALIDATION.MAX_LENGTH` | Validator (`LogLimits`) |
| `count` between 1 and `LogLimits.ClientErrorMaxCount` = 10,000 | `VALIDATION.BETWEEN` | Validator |
| At most `RateLimiting:ClientLogPermitLimit` (default 30) requests per `ClientLogWindowSeconds` (default 60) per signed-in user, counted per client IP when there is no user id. Over the limit → 429, and the refusal is logged as a Warning with the client IP. | `COMMON.TOO_MANY_REQUESTS` (429) | `Api/AuthRateLimiting.cs`, `[EnableRateLimiting(RateLimitSettings.ClientLogPolicy)]` |
| Log injection: control characters become spaces, so a message can't fake extra lines in a plain-text log. Line breaks are kept only in the stack. | — | Handler (`LogText.Clean`) |
| Level: browser errors are Warning, not Error. Error is kept for unexpected server failures. | — | Handler |

The server-wide logging rules still apply here. Never log a password, token, email, phone number, request body, query string or headers. The DTO is shaped so that the browser sends none of them. The `message` and `stack` text is whatever the browser's error said.

## Calculations

None. The return value is `errors.Count`, the number of entries written.

## Related

- User guide: none. The screen-level effect is the "reference" number shown with a server error, described in `docs/user-guide/en/00-introduction.md`.
- Vault: `PMS_Memory/01 Architecture/Backend Architecture.md` (the **Logging** paragraph); there is no feature note of its own.
- Plan: `docs/logging-plan.md` (decisions, limits, tests). `docs/desktop-offline-plan.md` phase 6 covers the desktop edition: logs go to a local file with an "export logs" zip button and are never sent to a server.
- Tests: `tests/PMS.Api.IntegrationTests/LoggingTests.cs` (`BrowserErrors_AreLogged_ForSignedInUsersOnly`, `ABrowserReportTooBig_IsRefused`, `NoPasswordTokenOrEmail_EverReachesALogLine`) and `src/Frontend/e2e/logging.spec.ts` (a page error reaches `POST /api/client-logs`).
- Code: `Common/Logging/LogLimits.cs`, `Common/Logging/LogText.cs`, `SharedKernel/Dtos/DiagnosticsDtos.cs`, `SharedKernel/Common/Settings/RateLimitSettings.cs`.
