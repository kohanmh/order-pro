using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Create;

public sealed record CreateVendorBranchAccessRequestCommand(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    Guid VendorId) : ICommand<Guid>;
