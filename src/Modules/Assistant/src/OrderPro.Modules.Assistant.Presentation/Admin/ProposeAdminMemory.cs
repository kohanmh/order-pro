using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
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
                    ResolveUserId(request.UserId, claims),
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

    /// <summary>
    /// Admin UI may send <c>userId</c> as <c>""</c> when omitted; bind as string so empty
    /// does not 400 on Guid JSON conversion, then fall back to the caller claim.
    /// </summary>
    private static Guid ResolveUserId(string? userId, ClaimsPrincipal claims)
    {
        if (Guid.TryParse(userId, out Guid parsed) && parsed != Guid.Empty)
        {
            return parsed;
        }

        return claims.GetUserId();
    }

    internal sealed class Request
    {
        public string? UserId { get; init; }
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
        public string? Category { get; init; }
        public string? Value { get; init; }
    }
}
