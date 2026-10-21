using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Commands.Delete;

internal sealed class DeleteContentDraftCommandValidator : AbstractValidator<DeleteContentDraftCommand>
{
    public DeleteContentDraftCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
