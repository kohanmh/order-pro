using System.Text;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Export.Queries.ExportEngagementMasterData;

namespace OrderPro.Modules.Engagement.Presentation.Export;

internal sealed class ExportEngagementMasterData : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("engagement/admin/export/{resource}", async (
            string resource,
            bool? activeOnly,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<EngagementExportResponse> result =
                await sender.Send(
                    new ExportEngagementMasterDataQuery(resource, activeOnly == true),
                    cancellationToken);

            return result.Match(
                value => Results.File(
                    Encoding.UTF8.GetBytes(value.Content),
                    "text/csv",
                    $"{value.Resource}.csv"),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Export)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Engagement);
    }
}
