namespace OrderPro.Modules.MarketingIntel.Application.Audit.Queries;

public sealed record ListedAudit(Guid Id, Guid? ActorId, string Action, string Subject, DateTime OccurredAtUtc);
