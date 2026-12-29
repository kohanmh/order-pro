using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategory;

namespace OrderPro.Modules.Catalog.Presentation.Categories;

internal sealed class GetAdminCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/admin/categories/{id:guid}", async (
            Guid id,
            ClaimsPrincipal user,
            IAuthorizationService authorization,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            bool canReadOrderMethodNames = user.Identity?.IsAuthenticated == true
                && (await authorization.AuthorizeAsync(user, "orders-read")).Succeeded;
            Result<CategoryAdminDetailResponse> result =
                await sender.Send(new GetAdminCategoryQuery(id, canReadOrderMethodNames), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadCategories)
        .Produces<Result<CategoryAdminDetailResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Categories);
    }
}
