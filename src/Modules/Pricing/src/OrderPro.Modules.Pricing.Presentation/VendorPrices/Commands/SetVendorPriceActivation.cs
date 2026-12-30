using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.SetVendorPriceActivation;

namespace OrderPro.Modules.Pricing.Presentation.VendorPrices;

internal sealed class SetVendorPriceActivation : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPatch("pricing/admin/vendor-prices/{id:guid}/activation", async (
            Guid id,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Guid? actor = CurrentUser.TryGetId(claims, out Guid userId) ? userId : null;
            var command = new SetVendorPriceActivationCommand(
                Id: id,
                IsActive: request.IsActive,
                RowVersion: request.RowVersion ?? string.Empty,
                IdempotencyKey: request.IdempotencyKey ?? string.Empty,
                ActorUserId: actor);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.UpdateVendorPrices)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorPrices);
    }

    internal sealed class Request
    {
        public bool IsActive { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public string RowVersion { get; init; } = string.Empty;
    }
}
