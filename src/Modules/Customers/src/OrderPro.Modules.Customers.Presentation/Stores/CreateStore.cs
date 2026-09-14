using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateStore;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class CreateStore : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("customers/{customerId:guid}/stores", async (
            Guid customerId,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            var command = new CreateStoreCommand(
                ActorUserId: userId,
                CustomerId: customerId,
                Name: request.Name,
                Code: request.Code,
                IdempotencyKey: request.IdempotencyKey,
                Phone: request.Phone,
                Fax: request.Fax,
                Address: request.Address,
                PostalCode: request.PostalCode,
                Latitude: request.Latitude,
                Longitude: request.Longitude,
                CityId: request.CityId,
                TagCode: request.TagCode,
                NfcTagUid: request.NfcTagUid,
                VisitQrCode: request.VisitQrCode,
                Description: request.Description,
                DiscountPercent: request.DiscountPercent,
                CategoryIds: request.CategoryIds,
                AllowedPaymentMethodIds: request.AllowedPaymentMethodIds,
                AllowedDeliveryMethodIds: request.AllowedDeliveryMethodIds,
                IsActive: request.IsActive);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(
                id => Results.Created($"/stores/{id}", new { id }),
                ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stores);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
        public string? Phone { get; init; }
        public string? Fax { get; init; }
        public string? Address { get; init; }
        public string? PostalCode { get; init; }
        public decimal? Latitude { get; init; }
        public decimal? Longitude { get; init; }
        public int? CityId { get; init; }
        public string? TagCode { get; init; }
        public string? NfcTagUid { get; init; }
        public string? VisitQrCode { get; init; }
        public string? Description { get; init; }
        public decimal DiscountPercent { get; init; }
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
        public IReadOnlyList<Guid>? AllowedPaymentMethodIds { get; init; }
        public IReadOnlyList<Guid>? AllowedDeliveryMethodIds { get; init; }
        public bool IsActive { get; init; } = true;
    }
}
