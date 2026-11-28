

namespace OrderPro.Modules.Ordering.Application.Capabilities.Queries.GetServiceCapabilities;

public sealed record ServiceCapabilityResponse(
    string Service,
    IReadOnlyList<string> Capabilities,
    string DataOwnership,
    string ConsistencyModel);
