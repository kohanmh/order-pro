using FluentValidation;

namespace OrderPro.Modules.Inventory.Application.CycleCounts;

internal sealed class PostCycleCountCommandValidator : AbstractValidator<PostCycleCountCommand>
{
    public PostCycleCountCommandValidator()
    {
        RuleFor(x => x.CycleCountId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
