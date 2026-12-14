using FluentValidation;

namespace OrderPro.Modules.Identity.Application.Otps.Commands.StartCustomerRegistration;

internal sealed class StartCustomerRegistrationCommandValidator : AbstractValidator<StartCustomerRegistrationCommand>
{
    public StartCustomerRegistrationCommandValidator()
    {
        RuleFor(x => x.Mobile).Must(value => HasValue(value, 30)).WithMessage("شماره موبایل معتبر وارد کنید.");
        RuleFor(x => x.NationalCode).Must(value => HasValue(value, 20)).WithMessage("کد ملی باید ۱۰ رقم باشد.");
        RuleFor(x => x.FirstName).Must(value => HasValue(value, 150)).WithMessage("نام باید بین ۱ تا ۱۵۰ نویسه باشد.");
        RuleFor(x => x.LastName).Must(value => HasValue(value, 150)).WithMessage("نام خانوادگی باید بین ۱ تا ۱۵۰ نویسه باشد.");
        RuleFor(x => x.Email).Cascade(CascadeMode.Stop)
            .Must(value => HasValue(value, 150)).WithMessage("نشانی ایمیل معتبر وارد کنید.")
            .EmailAddress().WithMessage("نشانی ایمیل معتبر وارد کنید.");
    }

    private static bool HasValue(string? value, int maximumLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= maximumLength;
}
