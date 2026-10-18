using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Admin;

internal sealed class UpdateAdminMemory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("assistant/admin/memories/{id:guid}", async (
            Guid id,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = string.Equals(request.Status, "Rejected", StringComparison.OrdinalIgnoreCase)
                ? await sender.Send(new AdminRejectMemoryCommand(id, claims.GetUserId()), cancellationToken)
                : await sender.Send(new AdminConfirmMemoryCommand(id, claims.GetUserId()), cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageMemory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }

    internal sealed class Request
    {
        public string? Status { get; init; }
    }
}
