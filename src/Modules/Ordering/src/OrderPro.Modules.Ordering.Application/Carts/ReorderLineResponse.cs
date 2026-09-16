namespace OrderPro.Modules.Ordering.Application.Carts;

public sealed record ReorderLineResponse(Guid ProductId, int Quantity);
