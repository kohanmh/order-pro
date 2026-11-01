using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.ListPolicies;

public sealed record ListPoliciesQuery(bool ActiveOnly = false) : IQuery<IReadOnlyList<ListedPolicy>>;
