using System.Diagnostics;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Http;

internal sealed class HttpAssistantGateway(
    ILogger<HttpAssistantGateway> logger, CatalogPublicApiGateway? catalog = null, InventoryPublicApiGateway? inventory = null, FieldSalesPublicApiGateway? fieldSales = null, SalesAiPublicApiGateway? salesAi = null) : IAssistantHttpGateway
{

    public async Task<Result<string>> SendAsync(
        string clientName,
        string method,
        string path,
        string bearer,
        string? jsonBody,
        CancellationToken cancellationToken)
    {
        if (string.Equals(clientName, "Assistant.Catalog", StringComparison.Ordinal))
        {
            try
            {
                return catalog is null
                    ? Result.Failure<string>(AssistantErrors.DependencyUnavailable)
                    : await catalog.SendAsync(method, path, bearer, jsonBody, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                LogFailure(clientName, "timeout", 0, AssistantErrors.ProviderTimeout.Code);
                return Result.Failure<string>(AssistantErrors.ProviderTimeout);
            }
            catch (Exception exception)
            {
                if (logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning(exception, "Catalog PublicApi dependency failed.");
                }
                return Result.Failure<string>(AssistantErrors.DependencyUnavailable);
            }
        }
        if (string.Equals(clientName, "Assistant.Inventory", StringComparison.Ordinal))
        {
            try
            {
                return inventory is null ? Result.Failure<string>(AssistantErrors.DependencyUnavailable)
                    : await inventory.SendAsync(method, path, bearer, jsonBody, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                return Result.Failure<string>(AssistantErrors.ProviderTimeout);
            }
            catch (Exception exception)
            {
                if (logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning(exception, "Inventory PublicApi dependency failed.");
                }
                return Result.Failure<string>(AssistantErrors.DependencyUnavailable);
            }
        }
        if (string.Equals(clientName, "Assistant.FieldSales", StringComparison.Ordinal))
        {
            try
            {
                return fieldSales is null ? Result.Failure<string>(AssistantErrors.DependencyUnavailable)
                    : await fieldSales.SendAsync(method, path, bearer, jsonBody, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                return Result.Failure<string>(AssistantErrors.ProviderTimeout);
            }
            catch (Exception exception)
            {
                if (logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning(exception, "FieldSales PublicApi dependency failed.");
                }
                return Result.Failure<string>(AssistantErrors.DependencyUnavailable);
            }
        }
        if (string.Equals(clientName, "Assistant.SalesAi", StringComparison.Ordinal))
        {
            try
            {
                return salesAi is null ? Result.Failure<string>(AssistantErrors.DependencyUnavailable)
                    : await salesAi.SendAsync(method, path, bearer, jsonBody, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                return Result.Failure<string>(AssistantErrors.ProviderTimeout);
            }
            catch (Exception exception)
            {
                if (logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning(exception, "SalesAi PublicApi dependency failed.");
                }
                return Result.Failure<string>(AssistantErrors.DependencyUnavailable);
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        return Result.Failure<string>(AssistantErrors.DependencyUnavailable);
    }

    private void LogFailure(string service, string stage, int status, string code)
    {
        if (!logger.IsEnabled(LogLevel.Warning))
        {
            return;
        }

        string traceId = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
        logger.LogWarning(
            "Assistant dependency failed. Service={Service} Stage={Stage} Status={Status} Code={Code} TraceId={TraceId}",
            service,
            stage,
            status,
            code,
            traceId);
    }

}

internal static class AssistantHttpStatus
{
    internal static bool CanRetry(string method, int status) =>
        string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase)
        && status is 429 or 502 or 503 or 504;

    internal static bool RetryAfterFits(RetryConditionHeaderValue? retryAfter, TimeSpan remaining, DateTimeOffset now)
    {
        TimeSpan suggested = SuggestedDelay(retryAfter, 0, now);
        return suggested <= remaining;
    }

    internal static TimeSpan RetryDelay(RetryConditionHeaderValue? retryAfter, int attempt) =>
        RetryDelay(retryAfter, attempt, DateTimeOffset.UtcNow);

    internal static TimeSpan RetryDelay(RetryConditionHeaderValue? retryAfter, int attempt, DateTimeOffset now)
    {
        TimeSpan suggested = SuggestedDelay(retryAfter, attempt, now);
        if (suggested < TimeSpan.Zero)
        {
            suggested = TimeSpan.Zero;
        }

        return suggested > TimeSpan.FromSeconds(2) ? TimeSpan.FromSeconds(2) : suggested;
    }

    internal static Error Map(string service, int status) => status switch
    {
        400 or 422 => Error.Problem("Assistant.Invalid", "درخواست این سرویس پذیرفته نشد."),
        401 => Error.Problem("Assistant.Unauthorized", "نشست معتبر نیست."),
        403 => Error.Problem("Assistant.ToolDenied", "مجوز این عملیات برای نقش فعلی نیست."),
        404 => Error.NotFound("Assistant.NotFound", "مورد درخواستی پیدا نشد."),
        409 => Error.Conflict("Assistant.Conflict", "این عملیات با وضعیت فعلی در تعارض است."),
        429 => Error.Problem("Assistant.RateLimited", "سرویس موقتاً درخواست را محدود کرده است."),
        >= 500 => Error.Failure("Assistant.DependencyUnavailable", "سرویس مقصد پاسخ نداد."),
        _ => Error.Problem("Assistant.ToolDenied", $"پاسخ سرویس {service} پذیرفته نشد.")
    };

    private static TimeSpan SuggestedDelay(RetryConditionHeaderValue? retryAfter, int attempt, DateTimeOffset now)
    {
        if (retryAfter?.Delta is TimeSpan delta)
        {
            return delta;
        }

        if (retryAfter?.Date is DateTimeOffset date)
        {
            return date - now;
        }

        return TimeSpan.FromMilliseconds(200 * (attempt + 1));
    }
}
