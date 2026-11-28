

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.SearchPaymentMethods;

public sealed record SearchPaymentMethodResponse(Guid Id, string Name);

public sealed record SearchPaymentMethodsResponse(
    IReadOnlyList<SearchPaymentMethodResponse> Items,
    string? NextCursor,
    bool HasNextPage);
