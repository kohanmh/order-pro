using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

public sealed record GetCartDiscountSuggestionsQuery(
    Guid ActorUserId,
    Guid CartId,
    string BearerToken,
    Guid? PaymentMethodId = null,
    Guid? VendorBranchId = null,
    IReadOnlySet<Guid>? AllowedProductIds = null) : IQuery<CartDiscountSuggestionsPageResponse>;
