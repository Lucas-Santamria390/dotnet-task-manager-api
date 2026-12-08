using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace TaskManager.Api.Common;

/// <summary>Raised when a registration uses an email that already exists.</summary>
public sealed class EmailAlreadyInUseException(string email)
    : Exception($"The email '{email}' is already registered.");

/// <summary>Translates unhandled exceptions into RFC 9110 ProblemDetails responses.</summary>
public sealed partial class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is EmailAlreadyInUseException)
        {
            LogEmailAlreadyInUse();
            await WriteProblemAsync(httpContext, ConflictProblem(httpContext), cancellationToken);
            return true;
        }

        if (exception is BadHttpRequestException badRequestException)
        {
            LogBadRequest(badRequestException.StatusCode);
            await WriteProblemAsync(
                httpContext,
                new ProblemDetails
                {
                    Status = badRequestException.StatusCode,
                    Title = "Bad request",
                    Detail = "The request body could not be read. Check that it is valid JSON and matches the documented schema.",
                    Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
                    Instance = httpContext.Request.Path
                },
                cancellationToken);

            return true;
        }

        LogUnhandledException(exception, httpContext.Request.Method, httpContext.Request.Path, httpContext.TraceIdentifier);

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred",
            Detail = "The server could not process the request. Use the traceId when reporting the issue.",
            Type = "https://tools.ietf.org/html/rfc9110#section-15.6.1",
            Instance = httpContext.Request.Path
        };
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        await WriteProblemAsync(httpContext, problem, cancellationToken);
        return true;
    }

    private static ProblemDetails ConflictProblem(HttpContext httpContext) => new()
    {
        Status = StatusCodes.Status409Conflict,
        Title = "Email already registered",
        Detail = "An account with this email already exists. Try logging in instead.",
        Type = "https://tools.ietf.org/html/rfc9110#section-15.5.10",
        Instance = httpContext.Request.Path
    };

    private static Task WriteProblemAsync(HttpContext httpContext, ProblemDetails problem, CancellationToken cancellationToken)
    {
        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return httpContext.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken);
    }

    [LoggerMessage(EventId = 1000, Level = LogLevel.Information, Message = "Registration rejected: the email is already in use.")]
    private partial void LogEmailAlreadyInUse();

    [LoggerMessage(EventId = 1001, Level = LogLevel.Warning, Message = "Rejected a request with status {StatusCode}: the body could not be read.")]
    private partial void LogBadRequest(int statusCode);

    [LoggerMessage(EventId = 1001, Level = LogLevel.Error, Message = "Unhandled exception while processing {Method} {Path}. TraceId: {TraceId}")]
    private partial void LogUnhandledException(Exception exception, string method, string path, string traceId);
}
