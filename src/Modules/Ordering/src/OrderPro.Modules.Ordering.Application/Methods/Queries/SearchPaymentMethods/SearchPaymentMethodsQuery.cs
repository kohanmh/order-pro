using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.SearchPaymentMethods;

public sealed record SearchPaymentMethodsQuery(
    string? Search,
    bool? Active,
    bool All,
    int Limit,
    string? Cursor) : IQuery<SearchPaymentMethodsResponse>;
