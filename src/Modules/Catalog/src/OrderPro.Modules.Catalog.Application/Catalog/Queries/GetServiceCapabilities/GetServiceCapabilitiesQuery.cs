using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Catalog.Queries.GetServiceCapabilities;

public sealed record GetServiceCapabilitiesQuery() : IQuery<ServiceCapabilityResponse>;
