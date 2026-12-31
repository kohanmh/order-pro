using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAdminPromotion;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAdminPromotions;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal sealed class GetAdminPromotion : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("engagement/admin/promotions/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PromotionAdminResponse> result =
                await sender.Send(new GetAdminPromotionQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .Produces<Result<PromotionAdminResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }
}
