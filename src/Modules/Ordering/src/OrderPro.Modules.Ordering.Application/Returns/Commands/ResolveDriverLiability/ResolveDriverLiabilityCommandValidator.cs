using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Returns.Commands.ResolveDriverLiability;

internal sealed class ResolveDriverLiabilityCommandValidator : AbstractValidator<ResolveDriverLiabilityCommand>
{
    public ResolveDriverLiabilityCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.LiabilityId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
