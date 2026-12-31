using OrderPro.BuildingBlocks.Application.Validation;
namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ApplyCartDiscountSuggestion;

internal sealed class ApplyCartDiscountSuggestionCommandValidator
    : AbstractValidator<ApplyCartDiscountSuggestionCommand>
{
    public ApplyCartDiscountSuggestionCommandValidator()
    {
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.BearerToken).NotEmpty();
        RuleFor(x => x.CartId).NotEmpty();
        RuleFor(x => x.SuggestionId).NotEmpty();
        RuleFor(x => x.VendorBranchId).NotEmpty();
        RuleFor(x => x.ExpectedCartRowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
