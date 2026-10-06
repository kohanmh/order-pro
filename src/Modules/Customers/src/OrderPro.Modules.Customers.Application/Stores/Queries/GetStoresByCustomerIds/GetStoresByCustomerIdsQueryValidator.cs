using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByCustomerIds;

internal sealed class GetStoresByCustomerIdsQueryValidator : AbstractValidator<GetStoresByCustomerIdsQuery>
{
    public GetStoresByCustomerIdsQueryValidator()
    {
        RuleFor(x => x.CustomerIds).NotNull();
        RuleFor(x => x.CustomerIds.Count).LessThanOrEqualTo(250);
        RuleForEach(x => x.CustomerIds).NotEmpty();
    }
}
