namespace OrderPro.Modules.Pricing.Application.Pricing.Queries.GetServiceCapabilities;

public sealed record ServiceCapabilityResponse(
    string Service,
    IReadOnlyList<string> Capabilities,
    string DataOwnership,
    string ConsistencyModel);
