using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.TransitionReturn;

internal sealed class TransitionReturnCommandValidator : AbstractValidator<TransitionReturnCommand>
{
    public TransitionReturnCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.ReturnId).NotEmpty();
        RuleFor(x => x.Action).NotEmpty().MaximumLength(40);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
