using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Methods;

namespace OrderPro.Modules.Ordering.Application.Methods.Commands.ImportOrderMethods;

public sealed record ImportOrderMethodRow(
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    bool IsDefault,
    bool IsActive,
    bool UsesCustomerCredit,
    bool UsesWallet);

public sealed record ImportOrderMethodResultLine(string Code, string Status, string? Error);

public sealed record ImportOrderMethodsResponse(
    int CreatedCount,
    int FailedCount,
    IReadOnlyList<ImportOrderMethodResultLine> Lines);

public sealed record ImportOrderMethodsCommand(
    Guid ActorId,
    string Kind,
    bool Preview,
    string IdempotencyKey,
    IReadOnlyList<ImportOrderMethodRow> Rows) : ICommand<ImportOrderMethodsResponse>;
