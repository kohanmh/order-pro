namespace OrderPro.Modules.MarketingIntel.Application.Events.ReadModels;

public sealed record ListEventsRow(
    Guid Id,
    string Name,
    Guid? CustomerId,
    Guid? UserId,
    Guid? StoreId,
    string Source,
    DateTime OccurredAtUtc);
