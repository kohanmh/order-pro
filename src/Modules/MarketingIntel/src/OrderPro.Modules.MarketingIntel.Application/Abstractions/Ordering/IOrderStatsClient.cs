namespace OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;

public sealed record IntelOrderStatDto(
    Guid CustomerId,
    Guid? UserId,
    int Frequency,
    long MonetaryMinorUnits,
    DateTime LastOrderAtUtc);

public sealed record IntelOrderCountDto(Guid CustomerId, int Count);

public interface IOrderStatsClient
{
    Task<IReadOnlyList<IntelOrderStatDto>> ListAsync(int days, CancellationToken cancellationToken);
    Task<IReadOnlyList<IntelOrderCountDto>> CountAsync(
        IReadOnlyList<Guid> customerIds,
        int days,
        CancellationToken cancellationToken);
}
