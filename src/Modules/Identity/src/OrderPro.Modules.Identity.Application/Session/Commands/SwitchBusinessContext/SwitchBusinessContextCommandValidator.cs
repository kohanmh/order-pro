using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Session.Commands.SwitchBusinessContext;

internal sealed class SwitchBusinessContextCommandValidator : AbstractValidator<SwitchBusinessContextCommand>
{
    public SwitchBusinessContextCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.ExternalSessionId).NotEmpty();
    }
}
