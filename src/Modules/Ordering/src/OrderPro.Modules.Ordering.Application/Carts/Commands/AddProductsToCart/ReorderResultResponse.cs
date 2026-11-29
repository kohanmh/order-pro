

using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

public sealed record ReorderResultResponse(
    Guid CartId,
    IReadOnlyList<ReorderLineResponse> Added,
    IReadOnlyList<SkippedReorderLineResponse> Skipped,
    bool Replayed,
    CartResponse? Cart = null);
