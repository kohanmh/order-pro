namespace OrderPro.Modules.SalesAi.Application.Decisions.Queries.ListDecisions;

public sealed record ListedDecision(
    Guid Id,
    string Kind,
    Guid? CustomerId,
    Guid? ProductId,
    string Outcome,
    string Reason,
    DateTime OccurredAtUtc);
