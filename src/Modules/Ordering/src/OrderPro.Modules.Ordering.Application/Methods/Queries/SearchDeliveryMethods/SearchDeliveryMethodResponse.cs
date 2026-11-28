

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.SearchDeliveryMethods;

public sealed record SearchDeliveryMethodResponse(Guid Id, string Name);

public sealed record SearchDeliveryMethodsResponse(
    IReadOnlyList<SearchDeliveryMethodResponse> Items,
    string? NextCursor,
    bool HasNextPage);
