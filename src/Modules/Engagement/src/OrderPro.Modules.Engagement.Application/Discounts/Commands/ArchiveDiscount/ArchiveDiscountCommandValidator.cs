using OrderPro.BuildingBlocks.Application.Validation;
using FluentValidation;

namespace OrderPro.Modules.Engagement.Application.Discounts.Commands.ArchiveDiscount;

internal sealed class ArchiveDiscountCommandValidator : AbstractValidator<ArchiveDiscountCommand>
{
    public ArchiveDiscountCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
    }
}
