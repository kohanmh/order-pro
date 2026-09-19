namespace OrderPro.Modules.Ordering.Application.Carts;

public sealed record ReorderResultResponse(
    Guid CartId,
    IReadOnlyList<ReorderLineResponse> Added,
    IReadOnlyList<SkippedReorderLineResponse> Skipped,
    bool Replayed);
