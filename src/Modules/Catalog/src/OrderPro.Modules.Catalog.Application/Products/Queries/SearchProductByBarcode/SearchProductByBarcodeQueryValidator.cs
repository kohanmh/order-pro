using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductByBarcode;

internal sealed class SearchProductByBarcodeQueryValidator : AbstractValidator<SearchProductByBarcodeQuery>
{
    public SearchProductByBarcodeQueryValidator()
    {
        RuleFor(x => x.Barcode).NotEmpty().MaximumLength(100);
    }
}
