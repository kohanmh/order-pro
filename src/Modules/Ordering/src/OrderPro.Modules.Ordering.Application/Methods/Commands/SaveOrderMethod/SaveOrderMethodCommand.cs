using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Methods;

namespace OrderPro.Modules.Ordering.Application.Methods.Commands.SaveOrderMethod;

public sealed record SaveOrderMethodCommand(
    Guid ActorId,
    string Kind,
    Guid? MethodId,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    bool IsDefault,
    bool IsActive,
    bool UsesCustomerCredit,
    bool UsesWallet,
    string? RowVersion,
    string IdempotencyKey) : ICommand<OrderMethodResponse>;
