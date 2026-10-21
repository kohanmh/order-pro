namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries;

public sealed record OperationalRecord(Guid Id, string Kind, string Label, DateTime? OccurredAtUtc);
