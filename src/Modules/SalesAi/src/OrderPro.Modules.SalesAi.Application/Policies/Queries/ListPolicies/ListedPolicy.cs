namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.ListPolicies;

public sealed record ListedPolicy(Guid Id, string Name, string RuleJson, bool IsActive);
