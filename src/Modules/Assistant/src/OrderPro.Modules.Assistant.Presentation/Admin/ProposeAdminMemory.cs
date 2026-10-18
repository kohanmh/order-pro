using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Admin;

internal sealed class ProposeAdminMemory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("assistant/admin/memories", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new ProposeMemoryCommand(
                    request.UserId == Guid.Empty ? claims.GetUserId() : request.UserId,
                    request.CustomerId,
                    request.StoreId,
                    request.Category ?? "PreferredBrand",
                    request.Value ?? string.Empty),
                cancellationToken);

            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageMemory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }

    internal sealed class Request
    {
        public Guid UserId { get; init; }
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
        public string? Category { get; init; }
        public string? Value { get; init; }
    }
}
