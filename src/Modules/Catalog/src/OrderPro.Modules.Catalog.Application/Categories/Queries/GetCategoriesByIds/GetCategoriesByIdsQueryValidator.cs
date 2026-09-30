using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetCategoriesByIds;

internal sealed class GetCategoriesByIdsQueryValidator : AbstractValidator<GetCategoriesByIdsQuery>
{
    public GetCategoriesByIdsQueryValidator()
    {
        RuleFor(x => x.Ids).NotNull();
        RuleFor(x => x.Ids.Count).LessThanOrEqualTo(200);
        RuleForEach(x => x.Ids).NotEmpty();
    }
}
