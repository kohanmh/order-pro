using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Catalog.Application.Products.Commands.RebuildSearchIndex;

namespace OrderPro.Modules.Catalog.Presentation.Maintenance;

internal sealed class RebuildSearchIndex : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/maintenance/rebuild-search-index", async (
            bool? apply,
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new RebuildSearchIndexCommand(Apply: apply == true, Limit: limit ?? 500);

            Result<SearchIndexMaintenanceResponse> result =
                await sender.Send(command, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Maintenance);
    }
}
