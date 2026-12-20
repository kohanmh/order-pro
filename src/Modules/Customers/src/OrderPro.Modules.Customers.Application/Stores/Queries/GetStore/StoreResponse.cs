using OrderPro.Modules.Customers.Application.Stores.Coverage;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStore;

public sealed record StoreCityResponse(int Id, string Name);

public sealed record StoreCustomerResponse(Guid Id, string Name);

public sealed record StoreAssignedCategoryResponse(Guid Id, string Name);

public sealed record StoreResponse(
    Guid Id,
    StoreCustomerResponse Customer,
    string Name,
    string Code,
    string Phone,
    string Fax,
    string Address,
    string PostalCode,
    decimal? Latitude,
    decimal? Longitude,
    StoreCityResponse? City,
    string TagCode,
    string NfcTagUid,
    string VisitQrCode,
    string Description,
    decimal DiscountPercent,
    IReadOnlyList<Guid> CategoryIds,
    IReadOnlyList<StoreAssignedCategoryResponse> Categories,
    IReadOnlyList<Guid> AllowedPaymentMethodIds,
    IReadOnlyList<Guid> AllowedDeliveryMethodIds,
    bool IsActive,
    DateTime CreatedAt,
    string RowVersion,
    IReadOnlyList<StoreCoverageOutcome> Coverage);
