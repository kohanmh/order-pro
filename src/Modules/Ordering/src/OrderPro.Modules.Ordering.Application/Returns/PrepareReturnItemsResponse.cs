

namespace OrderPro.Modules.Ordering.Application.Returns;

public sealed record PrepareReturnItemsResponse(Guid ReturnId, bool Replayed);
