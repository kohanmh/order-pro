using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Promotions;

internal sealed class PromotionRepository(EngagementDbContext context) : IPromotionRepository
{
    public async Task<Promotion?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Promotions.FindAsync([id], cancellationToken);

    public Task<Promotion?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        context.Promotions.SingleOrDefaultAsync(x => x.Code == code, cancellationToken);

    public void Insert(Promotion promotion) => context.Promotions.Add(promotion);

    public void Delete(Promotion promotion) => context.Promotions.Remove(promotion);

    public Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.Promotions.AnyAsync(
            x => x.Code == code && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(Promotion promotion, byte[] rowVersion) =>
        context.Entry(promotion).Property(x => x.RowVersion).OriginalValue = rowVersion;

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Promotions.AnyAsync(x => x.Id == id, cancellationToken);
}
