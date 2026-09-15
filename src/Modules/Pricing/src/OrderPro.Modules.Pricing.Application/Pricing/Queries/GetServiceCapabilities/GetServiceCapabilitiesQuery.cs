using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Pricing.Queries.GetServiceCapabilities;

public sealed record GetServiceCapabilitiesQuery() : IQuery<ServiceCapabilityResponse>;

public sealed record ServiceCapabilityResponse(
    string Service,
    IReadOnlyList<string> Capabilities,
    string DataOwnership,
    string ConsistencyModel);
