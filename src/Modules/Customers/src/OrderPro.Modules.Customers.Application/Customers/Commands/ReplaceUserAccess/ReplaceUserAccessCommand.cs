using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.ReplaceUserAccess;

public sealed record ReplaceUserAccessCommand(
    Guid UserId,
    string IdempotencyKey,
    IReadOnlyList<Guid>? CustomerIds,
    IReadOnlyList<Guid>? StoreIds) : ICommand<UserAccessResponse>;

public sealed record UserAccessResponse(
    Guid UserId,
    IReadOnlyList<Guid> CustomerIds,
    IReadOnlyList<Guid> StoreIds);
