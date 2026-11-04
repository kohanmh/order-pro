using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;

namespace OrderPro.Modules.MarketingIntel.Presentation.Host;

internal sealed class ListHostStores : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("marketing-intel/api/v1/stores", async (
            int page,
            int pageSize,
            Guid? customerId,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<HostStoreResponse>> result = await sender.Send(
                new ListHostStoresQuery(page, pageSize, customerId, searchTerm ?? string.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
}
