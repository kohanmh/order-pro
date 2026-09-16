namespace OrderPro.Modules.Ordering.Application.Carts;

public sealed record SkippedReorderLineResponse(Guid ProductId, string ReasonCode);
