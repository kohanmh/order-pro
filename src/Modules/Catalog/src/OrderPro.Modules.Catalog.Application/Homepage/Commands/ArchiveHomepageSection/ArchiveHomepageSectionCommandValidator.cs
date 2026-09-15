using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.Homepage.Commands.ArchiveHomepageSection;

internal sealed class ArchiveHomepageSectionCommandValidator : AbstractValidator<ArchiveHomepageSectionCommand>
{
    public ArchiveHomepageSectionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
