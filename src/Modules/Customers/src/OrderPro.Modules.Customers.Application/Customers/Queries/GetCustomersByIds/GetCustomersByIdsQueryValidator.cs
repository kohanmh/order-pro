using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomersByIds;

internal sealed class GetCustomersByIdsQueryValidator : AbstractValidator<GetCustomersByIdsQuery>
{
    public GetCustomersByIdsQueryValidator()
    {
        RuleFor(x => x.Ids).NotNull();
        RuleFor(x => x.Ids.Count).LessThanOrEqualTo(250);
        RuleForEach(x => x.Ids).NotEmpty();
    }
}
