using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Commands.SetBlacklistActive;

internal sealed class SetBlacklistActiveCommandValidator : AbstractValidator<SetBlacklistActiveCommand>
{
    public SetBlacklistActiveCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
