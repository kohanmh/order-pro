using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Returns.Queries.GetDriverLiabilities;

public sealed record GetDriverLiabilitiesQuery(Guid? DriverId, string? Status)
    : IQuery<IReadOnlyList<DriverLiabilityResponse>>;
