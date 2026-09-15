using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.RecordDiscountAttribution;

internal sealed class RecordDiscountAttributionCommandValidator
    : AbstractValidator<RecordDiscountAttributionCommand>
{
    public RecordDiscountAttributionCommandValidator()
    {
        RuleFor(x => x.DiscountUsageId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Lines).NotEmpty();
    }
}
