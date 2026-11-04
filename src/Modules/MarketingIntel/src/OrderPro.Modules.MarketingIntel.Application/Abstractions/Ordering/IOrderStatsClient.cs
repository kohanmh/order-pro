namespace OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;

public interface IOrderStatsClient
{
    Task<IReadOnlyList<IntelOrderStatDto>> ListAsync(int days, CancellationToken cancellationToken);
    Task<IReadOnlyList<IntelOrderCountDto>> CountAsync(
        IReadOnlyList<Guid> customerIds,
        int days,
        CancellationToken cancellationToken);
}
