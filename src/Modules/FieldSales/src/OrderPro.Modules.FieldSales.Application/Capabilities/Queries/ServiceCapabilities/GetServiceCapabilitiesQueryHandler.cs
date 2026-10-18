using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Application.Capabilities.Queries.ServiceCapabilities;

internal sealed class GetServiceCapabilitiesQueryHandler
    : IQueryHandler<GetServiceCapabilitiesQuery, ServiceCapabilityResponse>
{
    public Task<Result<ServiceCapabilityResponse>> Handle(
        GetServiceCapabilitiesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<Result<ServiceCapabilityResponse>>(new ServiceCapabilityResponse(
            "FieldSales",
            ["visits", "routes", "check-ins", "sales-tasks", "offline-sync"],
            "FieldSalesDatabase",
            "Local ACID"));
    }
}
