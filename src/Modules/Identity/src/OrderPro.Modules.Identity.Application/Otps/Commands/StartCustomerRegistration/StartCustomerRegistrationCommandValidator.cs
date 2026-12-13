using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.StartCustomerRegistration;

internal sealed class StartCustomerRegistrationCommandValidator : AbstractValidator<StartCustomerRegistrationCommand>
{
    public StartCustomerRegistrationCommandValidator()
    {
        RuleFor(x => x.Mobile).NotEmpty().MaximumLength(30);
        RuleFor(x => x.NationalCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(150);
    }
}
