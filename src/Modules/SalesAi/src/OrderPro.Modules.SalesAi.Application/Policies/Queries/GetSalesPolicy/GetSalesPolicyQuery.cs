using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicy;

public sealed record GetSalesPolicyQuery(Guid Id) : IQuery<SalesPolicyResponse>;
