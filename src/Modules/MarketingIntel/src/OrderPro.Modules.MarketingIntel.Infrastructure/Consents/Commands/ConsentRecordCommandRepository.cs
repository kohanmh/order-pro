using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Consents;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Consents.Commands;

internal sealed class ConsentRecordCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<ConsentRecord, Guid, MarketingIntelDbContext>(context), IConsentRecordCommandRepository
{
    public Task<ConsentRecord?> LatestConsentAsync(
        Guid? userId,
        string destination,
        IntelChannel channel,
        ConsentPurpose purpose,
        CancellationToken cancellationToken)
        => userId is Guid id
            ? FirstDescendingWhereAsync(item => item.Channel == channel && item.Purpose == purpose && item.UserId == id, item => item.RecordedAtUtc, item => item.RecordedAtUtc, cancellationToken)
            : FirstDescendingWhereAsync(item => item.Channel == channel && item.Purpose == purpose && item.Destination == destination, item => item.RecordedAtUtc, item => item.RecordedAtUtc, cancellationToken);
}
