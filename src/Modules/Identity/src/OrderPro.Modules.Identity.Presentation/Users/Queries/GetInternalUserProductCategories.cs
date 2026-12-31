using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Presentation.PushSubscriptions;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;
using MediatR;
using Microsoft.Extensions.Options;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class GetInternalUserProductCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("identity/internal/users/{id:guid}/product-categories", async (
            Guid id,
            HttpContext httpContext,
            IOptions<IdentityInternalOptions> options,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!InternalKey.Matches(httpContext, options.Value.InternalApiKey))
            {
                return Results.Unauthorized();
            }

            Result<IReadOnlyList<Guid>> result = await sender.Send(new GetUserProductCategoriesQuery(id), cancellationToken);
            if (result.IsFailure)
            {
                return Results.Ok(new { restricted = true, categoryIds = Array.Empty<Guid>() });
            }

            IReadOnlyList<Guid> ids = result.Value;
            return Results.Ok(new { restricted = ids.Count > 0, categoryIds = ids });
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Identity);
    }
}
