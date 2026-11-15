using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.Activation;

public sealed record HomepageSectionActivationCommand(
    Guid Id,
    bool IsActive,
    string IdempotencyKey) : ICommand;
