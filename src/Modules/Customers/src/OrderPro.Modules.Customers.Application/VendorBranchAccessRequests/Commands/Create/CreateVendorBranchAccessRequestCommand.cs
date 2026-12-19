using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Commands.Create;

public sealed record CreateVendorBranchAccessRequestCommand(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    Guid VendorId) : ICommand<Guid>;
