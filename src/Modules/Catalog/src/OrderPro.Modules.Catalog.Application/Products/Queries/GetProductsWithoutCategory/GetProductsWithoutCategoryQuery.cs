using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsWithoutCategory;

public sealed record GetProductsWithoutCategoryQuery(
    int? ExpectedCount = null,
    string? SnapshotToken = null) : IQuery<ProductCategoryAuditResponse>;

public sealed record ProductCategoryAuditResponse(
    int Count,
    IReadOnlyList<Guid> SampleIds,
    string SnapshotToken,
    bool Applied);
