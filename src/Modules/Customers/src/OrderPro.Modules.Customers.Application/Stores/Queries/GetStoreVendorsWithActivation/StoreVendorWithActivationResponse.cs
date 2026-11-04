namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorsWithActivation;

public sealed record StoreVendorWithActivationResponse(
    Guid Id,
    string Name,
    string? ImagePath,
    bool ActiveForStore);
