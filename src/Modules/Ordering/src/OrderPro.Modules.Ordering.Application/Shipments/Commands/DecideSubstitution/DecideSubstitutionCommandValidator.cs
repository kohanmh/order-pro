using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.DecideSubstitution;

internal sealed class DecideSubstitutionCommandValidator : AbstractValidator<DecideSubstitutionCommand>
{
    public DecideSubstitutionCommandValidator()
    {
        RuleFor(x => x.ActorId).NotEmpty();
        RuleFor(x => x.SubstitutionId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
