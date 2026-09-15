using FluentValidation;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveProductOffers;

internal sealed class ResolveProductOffersQueryValidator : AbstractValidator<ResolveProductOffersQuery>
{
    public ResolveProductOffersQueryValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty().Must(x => x.Count <= 500);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.ProductId).NotEmpty();
            line.RuleFor(x => x.Quantity).GreaterThan(0);
        });
        RuleFor(x => x.AccessToken).NotEmpty();
    }
}
