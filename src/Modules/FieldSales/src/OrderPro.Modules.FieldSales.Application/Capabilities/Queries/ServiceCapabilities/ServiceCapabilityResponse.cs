namespace OrderPro.Modules.FieldSales.Application.Capabilities.Queries.ServiceCapabilities;

public sealed record ServiceCapabilityResponse(
    string Service,
    IReadOnlyList<string> Capabilities,
    string DataOwnership,
    string ConsistencyModel);
