using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.GetAllOrderMethods;

public sealed record GetAllOrderMethodsQuery(string Kind, string SearchTerm = "")
    : IQuery<IReadOnlyList<OrderMethodLookupResponse>>;
