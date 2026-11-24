namespace OrderPro.Modules.Engagement.PublicApi;

public interface IEngagementApi
{
    Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(
        IReadOnlyList<EngagementPricePreviewItem> items,
        Guid? customerId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        Guid? vendorId = null,
        CancellationToken cancellationToken = default);
}
