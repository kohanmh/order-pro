using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

public sealed record GetCartDiscountSuggestionsQuery(
    Guid ActorUserId,
    Guid CartId,
    string BearerToken,
    Guid? PaymentMethodId = null) : IQuery<IReadOnlyList<CartDiscountSuggestionResponse>>;

public sealed record CartDiscountSuggestionResponse(
    Guid SuggestionId,
    Guid CartItemId,
    Guid VendorProductId,
    Guid ProductId,
    string ProductName,
    string ProductSku,
    Guid VendorId,
    Guid VendorBranchId,
    int CurrentQuantity,
    int TargetQuantity,
    int SuggestedQuantity,
    long UnitPriceMinorUnits,
    decimal DiscountPercent,
    long SavingsMinorUnits,
    long FinalPriceMinorUnits,
    long AdditionalSpendMinorUnits,
    int PiecesPerCarton,
    string CartRowVersion,
    IReadOnlyList<CartDiscountSuggestionBenefitResponse> Benefits,
    IReadOnlyList<CartDiscountSuggestionActionResponse> Actions);

public sealed record CartDiscountSuggestionBenefitResponse(
    Guid ProductId,
    string ProductName,
    decimal DiscountPercent,
    long DiscountAmountMinorUnits,
    IReadOnlyList<string> DiscountNames);

public sealed record CartDiscountSuggestionActionResponse(
    Guid ProductId,
    string ProductName,
    Guid VendorProductId,
    int CurrentQuantity,
    int TargetQuantity,
    int SuggestedQuantity);
