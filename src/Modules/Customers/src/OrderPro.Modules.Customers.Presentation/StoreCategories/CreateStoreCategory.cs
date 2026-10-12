using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.StoreCategories.Commands.Create;

namespace OrderPro.Modules.Customers.Presentation.StoreCategories;

internal sealed class CreateStoreCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("store-categories", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new CreateStoreCategoryCommand(
                request.Name,
                request.DiscountPercent,
                request.IsDefault,
                request.SortOrder,
                request.AllowedPaymentMethodIds,
                request.AllowedDeliveryMethodIds);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(
                id => Results.Created($"/store-categories/{id}", new { id }),
                ApiResults.Problem
            );
        })
        .RequireAuthorization(Permissions.MasterData)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.StoreCategories);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public decimal DiscountPercent { get; init; }
        public bool IsDefault { get; init; }
        public int SortOrder { get; init; }
        public IReadOnlyList<Guid>? AllowedPaymentMethodIds { get; init; }
        public IReadOnlyList<Guid>? AllowedDeliveryMethodIds { get; init; }
    }
}