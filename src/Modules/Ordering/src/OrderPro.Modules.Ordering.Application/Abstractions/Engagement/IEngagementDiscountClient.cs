using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Abstractions.Engagement;

public sealed record DiscountQuoteLine(
    Guid ItemId,
    Guid ProductId,
    Guid? VendorId,
    int Quantity,
    long UnitPriceMinorUnits,
    int PiecesPerCarton,
    IReadOnlyList<Guid> CategoryIds,
    Guid? VendorBranchId = null);

public sealed record DiscountAllocation(Guid ItemId, long AmountMinorUnits);

public sealed record AppliedCheckoutDiscount(
    Guid DiscountId,
    string Name,
    string Code,
    long AmountMinorUnits,
    int ReservedQuantity,
    IReadOnlyList<DiscountAllocation> Allocations);

public sealed record CheckoutDiscountQuote(
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TotalMinorUnits,
    IReadOnlyList<AppliedCheckoutDiscount> Applied);

public sealed record CheckoutDiscountReservation(
    Guid ReservationId,
    Guid OrderId,
    string State,
    DateTime ExpiresAtUtc,
    bool Replayed,
    CheckoutDiscountQuote Quote);

public sealed record CartPricePreviewLine(
    Guid ProductId,
    long UnitPriceMinorUnits,
    int Quantity,
    int PiecesPerCarton,
    IReadOnlyList<Guid> CategoryIds,
    Guid? VendorId);

public sealed record CartPricePreviewResult(Guid ProductId, decimal DiscountPercent);

public interface IEngagementDiscountClient
{
    Task<Result<IReadOnlyList<CartPricePreviewResult>>> PreviewPricesAsync(
        Guid? customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<CartPricePreviewLine> lines,
        string bearer,
        CancellationToken cancellationToken);

    Task<Result<CheckoutDiscountQuote>> QuoteAsync(
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        IReadOnlyList<string> coupons,
        IReadOnlyList<DiscountQuoteLine> lines,
        string bearer,
        CancellationToken cancellationToken,
        Guid? paymentMethodId = null);

    Task<Result<CheckoutDiscountReservation>> ReserveAsync(
        Guid orderId,
        Guid customerId,
        IReadOnlyList<Guid> customerCategories,
        IReadOnlyList<Guid> storeCategories,
        Guid paymentMethodId,
        IReadOnlyList<string> coupons,
        IReadOnlyList<DiscountQuoteLine> lines,
        string bearer,
        CancellationToken cancellationToken);

    Task<Result> ReleaseAsync(
        Guid reservationId,
        Guid orderId,
        string bearer,
        CancellationToken cancellationToken);

    Task<Result> CommitAsync(
        Guid reservationId,
        Guid orderId,
        string bearer,
        CancellationToken cancellationToken);
}
