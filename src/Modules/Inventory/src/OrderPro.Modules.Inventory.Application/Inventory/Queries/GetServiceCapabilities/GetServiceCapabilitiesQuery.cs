using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Application.Inventory.Queries.GetServiceCapabilities;

public sealed record GetServiceCapabilitiesQuery() : IQuery<ServiceCapabilityResponse>;

public sealed record ServiceCapabilityResponse(
    string Service,
    IReadOnlyList<string> Capabilities,
    string DataOwnership,
    string ConsistencyModel);

internal sealed class GetServiceCapabilitiesQueryHandler
    : IQueryHandler<GetServiceCapabilitiesQuery, ServiceCapabilityResponse>
{
    public Task<Result<ServiceCapabilityResponse>> Handle(
        GetServiceCapabilitiesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<Result<ServiceCapabilityResponse>>(new ServiceCapabilityResponse(
            "Inventory",
            ["warehouses", "stock", "reservations", "replenishment"],
            "InventoryDatabase",
            "Local ACID"));
    }
}
