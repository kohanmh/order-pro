using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSection;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSections;

namespace OrderPro.Modules.Catalog.Presentation.Homepage;

internal sealed class GetAdminHomepageSection : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/admin/homepage-sections/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<HomepageSectionAdminResponse> result =
                await sender.Send(new GetAdminHomepageSectionQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<HomepageSectionAdminResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Homepage);
    }
}
