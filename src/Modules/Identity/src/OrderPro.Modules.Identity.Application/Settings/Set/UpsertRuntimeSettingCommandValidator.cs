using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Settings.Set;

internal sealed class UpsertRuntimeSettingCommandValidator : AbstractValidator<UpsertRuntimeSettingCommand>
{
    public UpsertRuntimeSettingCommandValidator()
    {
        RuleFor(x => x.Key).NotEmpty();
    }
}
