using OrderPro.Modules.Catalog.Domain.Categories;
namespace OrderPro.Modules.Catalog.Domain.TaxRates;

public sealed record TaxRateCandidate(
    Guid Id,
    string Name,
    decimal Percent,
    bool IsDefault,
    bool IsActive,
    DateTime CreatedAtUtc);

public sealed record TaxCategoryNode(
    Guid Id,
    string Name,
    Guid? ParentId,
    Guid? TaxRateId,
    bool IsActive);

public sealed record EffectiveTaxRate(
    TaxRateCandidate Rate,
    TaxRateSource Source,
    TaxCategoryNode? Category);
