using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.StoreCategories.Queries.Get;

public sealed record StoreCategoryDetailResponse(
    Guid Id,
    string Name,
    decimal DiscountPercent,
    bool IsDefault,
    int SortOrder,
    IReadOnlyList<Guid> AllowedPaymentMethodIds,
    IReadOnlyList<Guid> AllowedDeliveryMethodIds);

public sealed record GetStoreCategoryQuery(Guid Id) : IQuery<StoreCategoryDetailResponse>;
