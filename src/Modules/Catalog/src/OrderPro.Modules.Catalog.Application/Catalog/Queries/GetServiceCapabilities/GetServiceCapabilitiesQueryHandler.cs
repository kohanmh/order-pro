using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Catalog.Queries.GetServiceCapabilities;

internal sealed class GetServiceCapabilitiesQueryHandler
    : IQueryHandler<GetServiceCapabilitiesQuery, ServiceCapabilityResponse>
{
    public Task<Result<ServiceCapabilityResponse>> Handle(
        GetServiceCapabilitiesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<Result<ServiceCapabilityResponse>>(new ServiceCapabilityResponse(
            "Catalog",
            [
                "products",
                "categories",
                "brands",
                "units",
                "media",
                "tax-rates",
                "persian-search",
                "audience-visibility",
                "wishlists",
                "homepage-sections"
            ],
            "CatalogDatabase",
            "Local ACID"));
    }
}
