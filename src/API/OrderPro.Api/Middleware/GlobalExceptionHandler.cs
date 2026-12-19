using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using OrderPro.BuildingBlocks.Infrastructure.Data;

namespace OrderPro.Api.Middleware;

internal sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IProblemDetailsService problemDetailsService)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (httpContext.RequestAborted.IsCancellationRequested)
        {
            return true;
        }

        PersistenceFailureInfo failure = PersistenceExceptionClassifier.Classify(exception);
        string traceId = GetTraceId(httpContext);
        (int status, string title, string type) = failure.Kind switch
        {
            PersistenceFailure.Concurrency or PersistenceFailure.UniqueConstraint =>
                (StatusCodes.Status409Conflict, "Conflict", "about:blank"),
            PersistenceFailure.Timeout or PersistenceFailure.Transient =>
                (StatusCodes.Status503ServiceUnavailable, "Service Unavailable", "about:blank"),
            PersistenceFailure.Cancellation =>
                (StatusCodes.Status503ServiceUnavailable, "Service Unavailable", "about:blank"),
            PersistenceFailure.NotApplicable when exception is TimeoutException =>
                (StatusCodes.Status503ServiceUnavailable, "Service Unavailable", "about:blank"),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error",
                "https://datatracker.ietf.org/doc/html/rfc7231#section-6.6.1")
        };

        LogLevel level = status == StatusCodes.Status500InternalServerError
            ? LogLevel.Error
            : LogLevel.Warning;
        if (failure.Kind != PersistenceFailure.Cancellation && logger.IsEnabled(level))
        {
            logger.Log(level,
                "Request failed with {ExceptionType}. Persistence failure: {PersistenceFailure}. SQL error: {ProviderErrorNumber}. Endpoint: {RequestName}. TraceId: {TraceId}. SpanId: {SpanId}",
                failure.ExceptionType,
                failure.Kind,
                failure.ProviderErrorNumber,
                httpContext.GetEndpoint()?.DisplayName,
                traceId,
                Activity.Current?.SpanId.ToString());
        }

        var problemDetails = new ProblemDetails
        {
            Status = status,
            Type = type,
            Title = title,
            Extensions = { ["traceId"] = traceId }
        };

        httpContext.Response.StatusCode = status;
        if (!await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails
        }))
        {
            await httpContext.Response.WriteAsJsonAsync(
                problemDetails, options: null, contentType: "application/problem+json", cancellationToken);
        }

        return true;
    }

    internal static void SetProblemDetailsTraceId(ProblemDetailsContext context) =>
        context.ProblemDetails.Extensions["traceId"] = GetTraceId(context.HttpContext);

    private static string GetTraceId(HttpContext context) =>
        Activity.Current is { IdFormat: ActivityIdFormat.W3C } activity
            ? activity.TraceId.ToString()
            : context.TraceIdentifier;
}
