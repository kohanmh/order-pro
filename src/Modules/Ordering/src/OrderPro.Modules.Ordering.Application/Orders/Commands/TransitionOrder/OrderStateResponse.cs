

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.TransitionOrder;

public sealed record OrderStateResponse(Guid OrderId, string Status, string RowVersion, bool IsReplay);
