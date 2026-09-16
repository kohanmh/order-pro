using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Application.Capabilities.Queries.GetServiceCapabilities;

public sealed record GetServiceCapabilitiesQuery() : IQuery<ServiceCapabilityResponse>;

public sealed record ServiceCapabilityResponse(
    string Service,
    IReadOnlyList<string> Capabilities,
    string DataOwnership,
    string ConsistencyModel);
