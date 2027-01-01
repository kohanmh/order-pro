namespace OrderPro.Modules.MarketingIntel.Application.Events.ReadModels;

public sealed record GetEventRow(
    Guid Id,
    string Name,
    Guid? CustomerId,
    Guid? UserId,
    Guid? StoreId,
    string Source,
    string IdempotencyScope,
    string SessionKey,
    string PayloadJson,
    string? EventKey,
    DateTime OccurredAtUtc,
    DateTime CreatedAtUtc);
