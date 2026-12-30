using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetAdminHomepageSectionProducts;

namespace OrderPro.Modules.Catalog.Presentation.Homepage;

internal sealed class GetAdminHomepageSectionProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/admin/homepage-section-products", async (
            int page,
            int pageSize,
            string? searchTerm,
            Guid? sectionId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetAdminHomepageSectionProductsQuery(
                Page: page,
                PageSize: pageSize,
                SearchTerm: searchTerm ?? string.Empty,
                SectionId: sectionId);

            Result<PaginatedResult<HomepageSectionProductAdminResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadHomepageSections)
        .Produces<Result<PaginatedResult<HomepageSectionProductAdminResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Homepage);
    }
}
