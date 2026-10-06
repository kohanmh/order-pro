using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.Activation;

public sealed record ProductActivationCommand(
    Guid Id,
    bool IsActive,
    string RowVersion,
    string IdempotencyKey) : ICommand;
