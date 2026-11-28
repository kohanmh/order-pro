using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;

public sealed record GetOrderMethodsQuery(string Kind, bool ActiveOnly)
    : IQuery<IReadOnlyList<OrderMethodResponse>>;
