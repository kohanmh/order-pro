using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminRouteStop;

public sealed record GetAdminRouteStopQuery(Guid Id, string AccessToken) : IQuery<AdminRouteStopDetailResponse>;
