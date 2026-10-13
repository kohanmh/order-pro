using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Settings.Reset;

internal sealed class ResetRuntimeSettingCommandValidator : AbstractValidator<ResetRuntimeSettingCommand>
{
    public ResetRuntimeSettingCommandValidator()
    {
        RuleFor(x => x.Key).NotEmpty();
    }
}
