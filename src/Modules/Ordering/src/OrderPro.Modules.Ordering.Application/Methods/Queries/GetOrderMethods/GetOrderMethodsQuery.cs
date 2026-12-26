namespace OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;

public sealed record GetOrderMethodsQuery(string Kind, bool ActiveOnly, string SearchTerm = "")
    : IQuery<IReadOnlyList<OrderMethodResponse>>;
