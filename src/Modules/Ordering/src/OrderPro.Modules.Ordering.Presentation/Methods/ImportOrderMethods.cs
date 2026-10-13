using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Methods.Commands.ImportOrderMethods;

namespace OrderPro.Modules.Ordering.Presentation.Methods;

internal sealed class ImportOrderMethods : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/methods/{kind}/import", async (
            string kind,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<ImportOrderMethodsResponse> result = await sender.Send(
                new ImportOrderMethodsCommand(
                    actorId,
                    kind,
                    request.Preview,
                    request.IdempotencyKey,
                    request.Rows ?? []),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageSettings)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Methods);
    }

    internal sealed class Request
    {
        public bool Preview { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public IReadOnlyList<ImportOrderMethodRow>? Rows { get; init; }
    }
}
