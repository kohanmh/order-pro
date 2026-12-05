using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Catalog.Application.ProductStockAlerts.Commands.CreateProductStockAlert;

namespace OrderPro.Modules.Catalog.Presentation.ProductStockAlerts;

internal sealed class CreateProductStockAlert : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/product-stock-alerts", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            if (VisitorStoreSessionContract.TryRead(claims, out _))
            {
                return Results.Forbid();
            }

            Result<Guid> result = await sender.Send(new CreateProductStockAlertCommand(
                userId, request.CustomerId, request.StoreId, request.VendorProductId), cancellationToken);
            return result.Match(
                id => Results.Json(new { id }, statusCode: StatusCodes.Status201Created),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCatalogRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }

    internal sealed record Request(Guid CustomerId, Guid StoreId, Guid VendorProductId);
}
