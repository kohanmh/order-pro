using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Mobile;

internal sealed class DeleteMobileMemory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("mobile/assistant/memories/{id:guid}", async (
            Guid id,
            Guid customerId,
            Guid storeId,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new DeleteMemoryCommand(id, claims.GetUserId(), customerId, storeId),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
