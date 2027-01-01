using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;
using OrderPro.Modules.Ordering.PublicApi.Intelligence;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Http;

internal sealed class OrderingPublicApiStatsClient(IOrderingIntelligenceApi ordering, IHttpContextAccessor http)
    : IOrderStatsClient
{
    public async Task<IReadOnlyList<IntelOrderStatDto>> ListAsync(int days, CancellationToken cancellationToken)
    {
        if (!OrderingRequest.HasBearerCaller(http))
        {
            return [];
        }

        Result<IReadOnlyList<OrderingIntelligenceStat>> result = await ordering.ListStatsAsync(Math.Clamp(days, 1, 3650), cancellationToken);
        return result.IsFailure ? [] : [.. result.Value.Select(item => new IntelOrderStatDto(
            item.CustomerId, item.UserId, item.Frequency, item.MonetaryMinorUnits, item.LastOrderAtUtc))];
    }

    public async Task<IReadOnlyList<IntelOrderCountDto>> CountAsync(
        IReadOnlyList<Guid> customerIds, int days, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. customerIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0 || !OrderingRequest.HasBearerCaller(http))
        {
            return [];
        }

        Result<IReadOnlyList<OrderingIntelligenceCount>> result = await ordering.CountOrdersAsync(ids, Math.Clamp(days, 1, 3650), cancellationToken);
        return result.IsFailure ? [] : [.. result.Value.Select(item => new IntelOrderCountDto(item.CustomerId, item.Count))];
    }
}
