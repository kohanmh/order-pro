using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByIds;

internal sealed class GetStoresByIdsQueryValidator : AbstractValidator<GetStoresByIdsQuery>
{
    public GetStoresByIdsQueryValidator()
    {
        RuleFor(x => x.Ids).NotNull();
        RuleFor(x => x.Ids.Count).LessThanOrEqualTo(250);
        RuleForEach(x => x.Ids).NotEmpty();
    }
}
