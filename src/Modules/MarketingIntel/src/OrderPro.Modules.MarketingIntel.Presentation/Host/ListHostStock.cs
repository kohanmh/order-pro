using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;

namespace OrderPro.Modules.MarketingIntel.Presentation.Host;

internal sealed class ListHostStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("marketing-intel/api/v1/stock", async (
            Guid? productId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<HostStockResponse>> result = await sender.Send(
                new ListHostStockQuery(productId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
}
