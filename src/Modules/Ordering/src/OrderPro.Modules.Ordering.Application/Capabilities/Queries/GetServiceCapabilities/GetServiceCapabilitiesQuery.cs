using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Capabilities.Queries.GetServiceCapabilities;

public sealed record GetServiceCapabilitiesQuery() : IQuery<ServiceCapabilityResponse>;
