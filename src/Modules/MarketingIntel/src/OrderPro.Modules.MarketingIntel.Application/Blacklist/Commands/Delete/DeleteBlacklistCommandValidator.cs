using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Commands.Delete;

internal sealed class DeleteBlacklistCommandValidator : AbstractValidator<DeleteBlacklistCommand>
{
    public DeleteBlacklistCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
