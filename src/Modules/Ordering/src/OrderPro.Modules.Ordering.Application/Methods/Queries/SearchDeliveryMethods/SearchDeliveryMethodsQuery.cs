using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.SearchDeliveryMethods;

public sealed record SearchDeliveryMethodsQuery(
    string? Search,
    bool? Active,
    bool All,
    int Limit,
    string? Cursor,
    Guid? VendorBranchId = null,
    string BearerToken = "") : IQuery<SearchDeliveryMethodsResponse>;
