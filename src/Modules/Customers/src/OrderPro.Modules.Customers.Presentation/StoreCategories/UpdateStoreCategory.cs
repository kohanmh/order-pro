using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.StoreCategories.Commands.Update;

namespace OrderPro.Modules.Customers.Presentation.StoreCategories;

internal sealed class UpdateStoreCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("store-categories/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateStoreCategoryCommand(
                id,
                request.Name,
                request.DiscountPercent,
                request.IsDefault,
                request.SortOrder,
                request.AllowedPaymentMethodIds,
                request.AllowedDeliveryMethodIds);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(
                () => Results.NoContent(),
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