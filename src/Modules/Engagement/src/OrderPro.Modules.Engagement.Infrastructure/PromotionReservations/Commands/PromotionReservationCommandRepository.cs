using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Domain.PromotionReservations;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Promotions;

internal sealed class PromotionReservationCommandRepository(CommandRepositoryContext<EngagementDbContext> session)
    : GenericCommandRepository<PromotionReservation, Guid, EngagementDbContext>(session), IPromotionReservationCommandRepository
{
    public Task<PromotionReservation?> GetByKeyAsync(string key, CancellationToken cancellationToken = default) =>
        SingleRelatedAsync<PromotionReservation>(x => x.IdempotencyKey == key, cancellationToken);

    public override Task<PromotionReservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        SingleRelatedAsync<PromotionReservation>(x => x.Id == id, cancellationToken);
}