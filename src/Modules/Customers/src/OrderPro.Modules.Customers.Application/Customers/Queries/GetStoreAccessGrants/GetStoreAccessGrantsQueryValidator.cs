using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetStoreAccessGrants;

internal sealed class GetStoreAccessGrantsQueryValidator : AbstractValidator<GetStoreAccessGrantsQuery>
{
    public GetStoreAccessGrantsQueryValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
    }
}
