using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.ImportAdminProducts;

public sealed record ImportAdminProductsCommand(string IdempotencyKey, string Csv) : ICommand;
