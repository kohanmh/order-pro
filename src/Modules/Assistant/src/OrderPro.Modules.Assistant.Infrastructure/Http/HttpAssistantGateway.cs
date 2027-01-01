using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Http;

internal sealed class HttpAssistantGateway(
    IHttpClientFactory httpClientFactory,
    ILogger<HttpAssistantGateway> logger, CatalogPublicApiGateway? catalog = null, InventoryPublicApiGateway? inventory = null, FieldSalesPublicApiGateway? fieldSales = null, SalesAiPublicApiGateway? salesAi = null) : IAssistantHttpGateway
{
    private static readonly TimeSpan RetryBudget = TimeSpan.FromSeconds(4);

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
        HttpClient client;
        try
        {
            client = httpClientFactory.CreateClient(clientName);
        }
        catch (InvalidOperationException)
        {
            return Result.Failure<string>(AssistantErrors.DependencyUnavailable);
        }

        if (client.BaseAddress is null || !client.BaseAddress.IsAbsoluteUri)
        {
            return Result.Failure<string>(AssistantErrors.DependencyUnavailable);
        }

        if (!Uri.TryCreate(path, UriKind.Relative, out _))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        var clock = Stopwatch.StartNew();
        try
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                using HttpRequestMessage request = Clone(method, path, bearer, jsonBody);
                using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
                string payload = response.StatusCode == System.Net.HttpStatusCode.NoContent
                    ? string.Empty
                    : await response.Content.ReadAsStringAsync(cancellationToken);
                int status = (int)response.StatusCode;
                if (response.IsSuccessStatusCode)
                {
                    if (!IsAcceptableBody(payload))
                    {
                        LogFailure(clientName, "response", status, "Assistant.InvalidBody");
                        return Result.Failure<string>(Error.Problem(
                            "Assistant.InvalidBody",
                            "پاسخ سرویس قابل خواندن نیست. دوباره تلاش کنید."));
                    }

                    return payload;
                }

                TimeSpan delay = AssistantHttpStatus.RetryDelay(response.Headers.RetryAfter, attempt, DateTimeOffset.UtcNow);
                TimeSpan remaining = RetryBudget - clock.Elapsed;
                if (attempt < 2
                    && AssistantHttpStatus.CanRetry(method, status)
                    && delay <= remaining
                    && AssistantHttpStatus.RetryAfterFits(response.Headers.RetryAfter, remaining, DateTimeOffset.UtcNow))
                {
                    await Task.Delay(delay, cancellationToken);
                    continue;
                }

                Error error = AssistantHttpStatus.Map(clientName, status);
                LogFailure(clientName, "http", status, error.Code);
                return Result.Failure<string>(error);
            }

            return Result.Failure<string>(AssistantErrors.DependencyUnavailable);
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
        catch (HttpRequestException)
        {
            LogFailure(clientName, "network", 0, AssistantErrors.DependencyUnavailable.Code);
            return Result.Failure<string>(AssistantErrors.DependencyUnavailable);
        }
        catch (InvalidOperationException)
        {
            LogFailure(clientName, "client", 0, AssistantErrors.DependencyUnavailable.Code);
            return Result.Failure<string>(AssistantErrors.DependencyUnavailable);
        }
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

    private static bool IsAcceptableBody(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            return true;
        }

        try
        {
            using var document = JsonDocument.Parse(payload);
            return document.RootElement.ValueKind is JsonValueKind.Object or JsonValueKind.Array;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static HttpRequestMessage Clone(string method, string path, string bearer, string? jsonBody)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (!string.IsNullOrWhiteSpace(bearer))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        }

        return request;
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
