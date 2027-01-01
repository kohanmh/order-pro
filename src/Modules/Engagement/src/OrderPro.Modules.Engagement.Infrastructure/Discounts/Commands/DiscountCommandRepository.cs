using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts;

[RegisterCommandRepositoryAsSelf]
internal sealed class DiscountCommandRepository(CommandRepositoryContext<EngagementDbContext> session)
    : GenericCommandRepository<Discount, Guid, EngagementDbContext>(session), IDiscountCommandRepository
{
    private static readonly string[] Targets =
    [
        "Tiers.GiftOptions.Items", "Tiers.Products", "Products", "CatalogCategories",
        "Customers", "CustomerCategories", "StoreCategories", "Vendors"
    ];

    public Task<Discount?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        LoadSingleSplitAsync(x => x.Id == id, cancellationToken, Targets);

    public async Task<IReadOnlyList<Discount>> GetManyForUpdateAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await LoadManySplitAsync(x => ids.Contains(x.Id), cancellationToken, Targets);
    }

    public async Task<IReadOnlyList<Discount>> GetManyForReservationAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await LoadAsync(x => ids.Contains(x.Id), cancellationToken);
    }

    public async Task<IReadOnlyList<Discount>> GetRunningForUpdateAsync(DateTime now, CancellationToken cancellationToken = default) =>
        await LoadOrderedSplitAsync(DiscountWindowPolicy.RunningAt(now), x => x.Priority, x => x.Id, cancellationToken, Targets);

    public Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Code == code && (excludeId == null || x.Id != excludeId), cancellationToken);

    public void SetOriginalRowVersion(Discount discount, byte[] rowVersion) =>
        SetOriginalValue(discount, x => x.RowVersion, rowVersion);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id, cancellationToken);
}