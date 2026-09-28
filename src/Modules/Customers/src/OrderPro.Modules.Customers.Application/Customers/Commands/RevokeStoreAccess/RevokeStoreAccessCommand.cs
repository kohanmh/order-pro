using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.RevokeStoreAccess;

public sealed record RevokeStoreAccessCommand(Guid Id) : ICommand;
