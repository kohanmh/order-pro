using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.MapStoreVendorBranch;

public sealed record MapStoreVendorBranchCommand(
    Guid StoreId,
    Guid VendorId,
    Guid VendorBranchId,
    Guid ActualBranchVendorId,
    string IdempotencyKey) : ICommand<Guid>;
