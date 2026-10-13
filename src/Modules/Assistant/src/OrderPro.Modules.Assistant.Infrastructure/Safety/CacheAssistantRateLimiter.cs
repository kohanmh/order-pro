using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Llm;

namespace OrderPro.Modules.Assistant.Infrastructure.Safety;

internal sealed class AssistantRateLimitOptions
{
    public const string SectionName = "Assistant:RateLimits";

    public int UserPerMinute { get; init; } = 20;
    public int CustomerPerMinute { get; init; } = 40;
    public int GlobalPerMinute { get; init; } = 200;
    public int ProviderPerMinute { get; init; } = 60;
}

internal sealed class CacheAssistantRateLimiter(
    ICacheService cache,
    IOptions<AssistantRateLimitOptions> options) : IAssistantRateLimiter
{
    public async Task<Result> ReserveTurnAsync(Guid userId, Guid customerId, CancellationToken cancellationToken)
    {
        AssistantRateLimitOptions cfg = options.Value;
        Result user = await ReserveAsync($"assistant:rl:user:{userId}", cfg.UserPerMinute, cancellationToken);
        if (user.IsFailure)
        {
            return user;
        }

        Result customer = await ReserveAsync($"assistant:rl:customer:{customerId}", cfg.CustomerPerMinute, cancellationToken);
        if (customer.IsFailure)
        {
            return customer;
        }

        return await ReserveAsync("assistant:rl:global", cfg.GlobalPerMinute, cancellationToken);
    }

    public Task<Result> ReserveProviderAsync(CancellationToken cancellationToken) =>
        ReserveAsync("assistant:rl:provider", options.Value.ProviderPerMinute, cancellationToken);

    private async Task<Result> ReserveAsync(string key, int limit, CancellationToken cancellationToken)
    {
        if (limit <= 0)
        {
            return Result.Failure(AssistantErrors.RateLimited);
        }

        int current = await cache.GetAsync<int?>(key, cancellationToken) ?? 0;
        if (current >= limit)
        {
            return Result.Failure(AssistantErrors.RateLimited);
        }

        await cache.SetAsync(key, current + 1, TimeSpan.FromMinutes(1), cancellationToken);
        return Result.Success();
    }
}
