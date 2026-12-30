using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSection;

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
            Result<HomepageSectionAdminDetailResponse> result =
                await sender.Send(new GetAdminHomepageSectionQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadHomepageSections)
        .Produces<Result<HomepageSectionAdminDetailResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Homepage);
    }
}
