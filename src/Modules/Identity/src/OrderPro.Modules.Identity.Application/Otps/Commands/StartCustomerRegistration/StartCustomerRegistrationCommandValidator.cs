using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.StartCustomerRegistration;

internal sealed class StartCustomerRegistrationCommandValidator : AbstractValidator<StartCustomerRegistrationCommand>
{
    public StartCustomerRegistrationCommandValidator()
    {
        RuleFor(x => x.Mobile).Must(value => HasValue(value, 30)).WithMessage("شماره موبایل معتبر وارد کنید.");
        RuleFor(x => x.NationalCode).Must(value => HasValue(value, 20)).WithMessage("کد ملی باید ۱۰ رقم باشد.");
        RuleFor(x => x.VerificationId).Must(value => HasValue(value, 64)).WithMessage("شناسه استعلام معتبر نیست.");
    }

    private static bool HasValue(string? value, int maximumLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= maximumLength;
}
