using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;

namespace OrderPro.Modules.Identity.Presentation;

public sealed class IdempotentRequestFilter : IEndpointFilter
{
    private const string IdempotencyKeyHeader = "Idempotency-Key";
    private static readonly TimeSpan DefaultCacheDuration = TimeSpan.FromMinutes(60);

    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        HttpContext httpContext = context.HttpContext;

        if (!httpContext.Request.Headers.TryGetValue(
                IdempotencyKeyHeader,
                out StringValues idempotenceKeyValue) ||
            !Guid.TryParse(idempotenceKeyValue, out Guid idempotenceKey))
        {
            return Results.Problem(
                title: "Bad Request",
                detail: $"Invalid or missing {IdempotencyKeyHeader} header",
                statusCode: StatusCodes.Status400BadRequest);
        }

        IMemoryCache cache = httpContext.RequestServices.GetRequiredService<IMemoryCache>();
        string cacheKey = $"idempotence:{idempotenceKey}";

        if (cache.TryGetValue(cacheKey, out int cachedStatusCode))
        {
            return Results.StatusCode(cachedStatusCode);
        }

        object? result = await next(context);

        if (result is IStatusCodeHttpResult { StatusCode: int statusCode })
        {
            cache.Set(cacheKey, statusCode, DefaultCacheDuration);
        }

        return result;
    }
}

public static class IdempotentRequestEndpointExtensions
{
    public static RouteHandlerBuilder WithIdempotentRequest(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<IdempotentRequestFilter>();
}
