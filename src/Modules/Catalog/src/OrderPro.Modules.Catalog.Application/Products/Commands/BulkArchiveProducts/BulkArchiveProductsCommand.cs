using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.BulkArchiveProducts;

public sealed record BulkArchiveProductItem(Guid Id, string RowVersion);

public sealed record BulkArchiveProductsCommand(
    string IdempotencyKey,
    IReadOnlyList<BulkArchiveProductItem> Items) : ICommand;
