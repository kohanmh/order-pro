using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.InquireCustomerRegistration;

internal sealed class InquireCustomerRegistrationCommandValidator : AbstractValidator<InquireCustomerRegistrationCommand>
{
    public InquireCustomerRegistrationCommandValidator()
    {
        RuleFor(x => x.Mobile).Must(value => HasValue(value, 30)).WithMessage("شماره موبایل معتبر وارد کنید.");
        RuleFor(x => x.NationalCode).Must(value => HasValue(value, 20)).WithMessage("کد ملی باید ۱۰ رقم باشد.");
        RuleFor(x => x.BirthDate).Must(value => HasValue(value, 20)).WithMessage("تاریخ تولد معتبر نیست.");
    }

    private static bool HasValue(string? value, int maximumLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= maximumLength;
}
