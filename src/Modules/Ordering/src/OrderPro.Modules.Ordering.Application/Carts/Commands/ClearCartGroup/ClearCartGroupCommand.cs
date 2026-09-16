using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ClearCartGroup;

public sealed record ClearCartGroupCommand(
    Guid ActorUserId,
    Guid CartId,
    Guid? VendorBranchId,
    string IdempotencyKey) : ICommand<CartResponse>;
