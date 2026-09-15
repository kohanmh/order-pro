using FluentValidation;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;

internal sealed class ResolveVerifiedOfferQuoteQueryValidator : AbstractValidator<ResolveVerifiedOfferQuoteQuery>
{
    public ResolveVerifiedOfferQuoteQueryValidator()
    {
        RuleFor(x => x.VendorProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThanOrEqualTo(1);
        RuleFor(x => x.AccessToken).NotEmpty();
    }
}
