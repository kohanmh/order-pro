using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.CreateStore;

public sealed record CreateStoreCommand(
    Guid ActorUserId,
    Guid CustomerId,
    string Name,
    string Code,
    string IdempotencyKey,
    string? Phone = null,
    string? Fax = null,
    string? Address = null,
    string? PostalCode = null,
    decimal? Latitude = null,
    decimal? Longitude = null,
    int? CityId = null,
    string? TagCode = null,
    string? NfcTagUid = null,
    string? VisitQrCode = null,
    string? Description = null,
    decimal DiscountPercent = 0,
    IReadOnlyList<Guid>? CategoryIds = null,
    IReadOnlyList<Guid>? AllowedPaymentMethodIds = null,
    IReadOnlyList<Guid>? AllowedDeliveryMethodIds = null,
    bool IsActive = true) : ICommand<Guid>;
