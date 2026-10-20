using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;

namespace OrderPro.Modules.MarketingIntel.Application.Rfm.Commands;

public sealed record RecomputeRfmCommand : ICommand<int>;

internal sealed class RecomputeRfmCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IOrderStatsClient orderStats)
    : ICommandHandler<RecomputeRfmCommand, int>
{
    public async Task<Result<int>> Handle(RecomputeRfmCommand request, CancellationToken cancellationToken)
    {
        IReadOnlyList<IntelOrderStatDto> stats =
            await orderStats.ListAsync(RfmScoring.WindowDays, cancellationToken);
        IReadOnlyList<CustomerRfm> rows = RfmScoring.Compute(
            stats.Select(item => new RfmOrderStat(
                item.CustomerId,
                item.UserId,
                item.Frequency,
                item.MonetaryMinorUnits,
                item.LastOrderAtUtc)).ToArray(),
            clock.UtcNow);
        store.ReplaceRfm(rows);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return rows.Count;
    }
}
