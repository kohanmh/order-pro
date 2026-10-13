using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Methods;
using OrderPro.Modules.Ordering.Application.Methods.Commands.SaveOrderMethod;

namespace OrderPro.Modules.Ordering.Presentation.Methods;

internal sealed class UpdateOrderMethod : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("ordering/admin/methods/{kind}/{id:guid}", async (
            string kind,
            Guid id,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            var command = new SaveOrderMethodCommand(
                actorId,
                kind,
                id,
                request.Code,
                request.Name,
                request.Description,
                request.SortOrder,
                request.IsDefault,
                request.IsActive,
                request.UsesCustomerCredit,
                request.UsesWallet,
                request.RowVersion,
                request.IdempotencyKey);

            Result<OrderMethodResponse> result = await sender.Send(command, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageSettings)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Methods);
    }

    internal sealed class Request
    {
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string? Description { get; init; }
        public int SortOrder { get; init; }
        public bool IsDefault { get; init; }
        public bool IsActive { get; init; }
        public bool UsesCustomerCredit { get; init; }
        public bool UsesWallet { get; init; }
        public string? RowVersion { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
