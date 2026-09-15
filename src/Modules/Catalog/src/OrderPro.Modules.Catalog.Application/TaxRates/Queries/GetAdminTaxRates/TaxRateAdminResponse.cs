namespace OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRates;

public sealed record TaxRateAdminResponse(
    Guid Id,
    string Name,
    decimal Percent,
    bool IsDefault,
    bool IsActive,
    DateTime CreatedAtUtc,
    string RowVersion);
