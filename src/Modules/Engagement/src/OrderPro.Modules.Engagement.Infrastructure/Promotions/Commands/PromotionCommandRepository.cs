using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Promotions;

internal sealed class PromotionCommandRepository(CommandRepositoryContext<EngagementDbContext> session)
    : GenericCommandRepository<Promotion, Guid, EngagementDbContext>(session), IPromotionCommandRepository
{
    public Task<Promotion?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        SingleRelatedAsync<Promotion>(x => x.Code == code, cancellationToken);

    public Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Code == code && (excludeId == null || x.Id != excludeId), cancellationToken);

    public void SetOriginalRowVersion(Promotion promotion, byte[] rowVersion) =>
        SetOriginalValue(promotion, x => x.RowVersion, rowVersion);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id, cancellationToken);
}