using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.RemoveStoreVendorBranch;

public sealed record RemoveStoreVendorBranchCommand(
    Guid StoreId,
    Guid Id) : ICommand;
