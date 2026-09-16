using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Application.Capabilities.Queries.GetServiceCapabilities;

internal sealed class GetServiceCapabilitiesQueryHandler
    : IQueryHandler<GetServiceCapabilitiesQuery, ServiceCapabilityResponse>
{
    public Task<Result<ServiceCapabilityResponse>> Handle(
        GetServiceCapabilitiesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<Result<ServiceCapabilityResponse>>(new ServiceCapabilityResponse(
            "Finance",
            ["invoices", "payments", "receivables", "credit-control"],
            "FinanceDatabase",
            "Local ACID"));
    }
}
