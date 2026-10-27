using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ActivationDiscount;

namespace OrderPro.Modules.Engagement.Presentation.Discounts;

internal sealed class ActivationDiscount : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPatch("engagement/admin/discounts/{id:guid}/activation", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new ActivationDiscountCommand(
                    id,
                    request.IsActive,
                    request.RowVersion ?? string.Empty,
                    request.IdempotencyKey ?? string.Empty),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Manage)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Discounts);
    }

    internal sealed class Request
    {
        public bool IsActive { get; init; }

        public string IdempotencyKey { get; init; } = string.Empty;

        public string RowVersion { get; init; } = string.Empty;
    }
}
