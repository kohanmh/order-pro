using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.DeactivateMyStore;

public sealed record DeactivateMyStoreCommand(Guid UserId, Guid CustomerId, Guid StoreId) : ICommand;
