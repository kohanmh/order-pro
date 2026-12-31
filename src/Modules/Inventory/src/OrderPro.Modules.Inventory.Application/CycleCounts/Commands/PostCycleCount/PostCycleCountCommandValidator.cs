using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Inventory.Application.CycleCounts.Commands.PostCycleCount;

internal sealed class PostCycleCountCommandValidator : AbstractValidator<PostCycleCountCommand>
{
    public PostCycleCountCommandValidator()
    {
        RuleFor(x => x.CycleCountId).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
