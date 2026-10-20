using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Commands.Toggle;

internal sealed class ToggleBlacklistCommandValidator : AbstractValidator<ToggleBlacklistCommand>
{
    public ToggleBlacklistCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
