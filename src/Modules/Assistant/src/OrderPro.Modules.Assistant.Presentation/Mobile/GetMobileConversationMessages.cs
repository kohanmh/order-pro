using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Mobile;

internal sealed class GetMobileConversationMessages : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("mobile/assistant/conversations/{id:guid}/messages", async (
            Guid id,
            Guid customerId,
            Guid storeId,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<MobileHistoryResponse> result = await sender.Send(
                new GetMobileHistoryQuery(claims.GetUserId(), id, customerId, storeId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
