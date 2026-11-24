namespace OrderPro.Modules.Catalog.Application.Catalog.Queries.GetServiceCapabilities;

public sealed record ServiceCapabilityResponse(
    string Service,
    IReadOnlyList<string> Capabilities,
    string DataOwnership,
    string ConsistencyModel);
