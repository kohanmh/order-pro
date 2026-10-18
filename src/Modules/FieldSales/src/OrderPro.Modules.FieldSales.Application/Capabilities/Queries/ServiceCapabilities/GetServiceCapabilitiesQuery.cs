using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Capabilities.Queries.ServiceCapabilities;

public sealed record GetServiceCapabilitiesQuery() : IQuery<ServiceCapabilityResponse>;
