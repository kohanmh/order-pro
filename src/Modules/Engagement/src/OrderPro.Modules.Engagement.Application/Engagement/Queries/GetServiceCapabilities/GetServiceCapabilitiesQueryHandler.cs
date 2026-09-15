using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Engagement.Queries.GetServiceCapabilities;

internal sealed class GetServiceCapabilitiesQueryHandler
    : IQueryHandler<GetServiceCapabilitiesQuery, ServiceCapabilityResponse>
{
    public Task<Result<ServiceCapabilityResponse>> Handle(
        GetServiceCapabilitiesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<Result<ServiceCapabilityResponse>>(new ServiceCapabilityResponse(
            "Engagement",
            [
                "notifications",
                "campaigns",
                "templates",
                "preferences",
                "discounts",
                "banners",
                "promotions",
                "push-campaigns"
            ],
            "EngagementDatabase",
            "Local ACID"));
    }
}
