using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Stores.Commands.UpdateStore;

using OrderPro.Modules.Customers.Presentation;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class UpdateStore : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapStoreApi().MapPut("{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            ICacheService cacheService,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateStoreCommand(
                Id: id,
                IsActive: request.IsActive,
                RowVersion: request.RowVersion,
                IdempotencyKey: request.IdempotencyKey,
                DiscountPercent: request.DiscountPercent,
                CustomerId: request.CustomerId,
                Name: request.Name,
                Code: request.Code,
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
                CategoryIds: request.CategoryIds,
                AllowedPaymentMethodIds: request.AllowedPaymentMethodIds,
                AllowedDeliveryMethodIds: request.AllowedDeliveryMethodIds);

            Result result = await sender.Send(command, cancellationToken);
            if (result.IsSuccess)
            {
                await cacheService.RemoveAsync($"store:v2:{id}", cancellationToken);
            }

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Manage);
    }

    internal sealed class Request
    {
        public bool IsActive { get; init; } = true;
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
        public decimal DiscountPercent { get; init; }
        public Guid? CustomerId { get; init; }
        public string? Name { get; init; }
        public string? Code { get; init; }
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
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
        public IReadOnlyList<Guid>? AllowedPaymentMethodIds { get; init; }
        public IReadOnlyList<Guid>? AllowedDeliveryMethodIds { get; init; }
    }
}
