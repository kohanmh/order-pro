using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.GrantStoreAccess;

public sealed record GrantStoreAccessCommand(Guid UserId, Guid CustomerId, Guid StoreId) : ICommand;
