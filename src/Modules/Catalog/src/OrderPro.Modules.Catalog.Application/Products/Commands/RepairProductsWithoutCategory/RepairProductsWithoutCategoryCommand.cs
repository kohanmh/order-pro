using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsWithoutCategory;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.RepairProductsWithoutCategory;

public sealed record RepairProductsWithoutCategoryCommand(
    string Action,
    Guid? CategoryId = null,
    int? ExpectedCount = null,
    string? SnapshotToken = null) : ICommand<ProductCategoryAuditResponse>;
