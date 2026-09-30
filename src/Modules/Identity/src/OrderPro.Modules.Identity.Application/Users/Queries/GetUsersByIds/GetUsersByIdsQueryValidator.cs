using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Users.Queries.GetUsersByIds;

internal sealed class GetUsersByIdsQueryValidator : AbstractValidator<GetUsersByIdsQuery>
{
    public GetUsersByIdsQueryValidator()
    {
        RuleFor(x => x.Ids).NotNull();
        RuleFor(x => x.Ids.Count).LessThanOrEqualTo(250);
        RuleForEach(x => x.Ids).NotEmpty();
    }
}
