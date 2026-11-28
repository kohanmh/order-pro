

namespace OrderPro.Modules.Ordering.Application.Routing;

public sealed record RouteStopRequest(Guid OrderId, int? Sequence = null);
