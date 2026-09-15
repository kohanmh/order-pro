using FluentValidation;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveBulkEffectivePrices;

internal sealed class ResolveBulkEffectivePricesQueryValidator : AbstractValidator<ResolveBulkEffectivePricesQuery>
{
    public ResolveBulkEffectivePricesQueryValidator()
    {
        RuleFor(x => x.Items).NotEmpty().Must(x => x.Count <= 500);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.VendorProductId).NotEmpty();
            item.RuleFor(x => x.Quantity).GreaterThanOrEqualTo(1);
        });
        RuleFor(x => x.AccessToken).NotEmpty();
    }
}
