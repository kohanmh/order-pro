using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsage;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsages;

namespace OrderPro.Modules.Engagement.Presentation.Discounts;

internal sealed class GetAdminDiscountUsage : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("engagement/admin/discount-usages/{id:guid}", async (
            Guid id,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<DiscountUsageAdminResponse> result =
                await sender.Send(new GetAdminDiscountUsageQuery(id, AccessToken.From(httpContext)), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetDiscounts)
        .Produces<Result<DiscountUsageAdminResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Discounts);
    }
}
