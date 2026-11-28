
using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.Domain.TaxRates;

public static class TaxRateErrors
{
    public static Error NotFound(Guid taxRateId) =>
        Error.NotFound("TaxRates.NotFound", $"The tax rate with the identifier {taxRateId} was not found");

    public static readonly Error InvalidPercent =
        Error.Problem("TaxRates.InvalidPercent", "Tax percent must be between 0 and 100");

    public static readonly Error NameAlreadyExists =
        Error.Conflict("TaxRates.NameAlreadyExists", "Tax rate name already exists");

    public static readonly Error DefaultAlreadyExists =
        Error.Conflict("TaxRates.DefaultAlreadyExists", "An active default tax rate already exists");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("TaxRates.ConcurrencyConflict", "Tax rate changed since it was loaded");

    public static readonly Error InvalidRowVersion =
        Error.Problem("TaxRates.InvalidRowVersion", "Invalid row version");
}
