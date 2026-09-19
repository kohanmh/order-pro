using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminDriverLiabilities;

public sealed record GetAdminDriverLiabilitiesQuery() : IQuery<IReadOnlyList<DriverLiabilityResponse>>;
