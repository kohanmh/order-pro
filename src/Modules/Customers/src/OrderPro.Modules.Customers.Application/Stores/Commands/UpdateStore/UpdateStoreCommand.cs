using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.UpdateStore;

public sealed record UpdateStoreCommand(
    Guid Id,
    bool IsActive,
    string RowVersion,
    string IdempotencyKey,
    decimal DiscountPercent,
    Guid? CustomerId = null,
    string? Name = null,
    string? Code = null,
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
    IReadOnlyList<Guid>? CategoryIds = null,
    IReadOnlyList<Guid>? AllowedPaymentMethodIds = null,
    IReadOnlyList<Guid>? AllowedDeliveryMethodIds = null) : ICommand;
