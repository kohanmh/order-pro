using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public static class CustomerRegistrationErrors
{
    public static readonly Error ShahkarMismatch = Error.Problem(
        "Registration.ShahkarMismatch",
        "شماره موبایل وارد شده متعلق به کد ملی نیست.");

    public static readonly Error IdentityUnavailable = Error.Problem(
        "Registration.IdentityUnavailable",
        "اطلاعات هویتی در دسترس نیست.");

    public static readonly Error PersonDeceased = Error.Problem(
        "Registration.PersonDeceased",
        "شخص مورد نظر در قید حیات نمی باشد");

    public static readonly Error InquiryRequired = Error.Problem(
        "Registration.InquiryRequired",
        "ابتدا استعلام اطلاعات هویتی را انجام دهید.");

    public static readonly Error InquiryExpired = Error.Problem(
        "Registration.InquiryExpired",
        "اعتبار استعلام به پایان رسیده است. لطفاً دوباره استعلام کنید.");

    public static readonly Error InquiryMismatch = Error.Problem(
        "Registration.InquiryMismatch",
        "نتیجه استعلام با اطلاعات وارد شده مطابقت ندارد.");

    public static readonly Error InvalidNationalCode = Error.Problem(
        "Registration.InvalidNationalCode",
        "کد ملی باید ۱۰ رقم باشد.");

    public static readonly Error InvalidVerificationId = Error.Problem(
        "Registration.InvalidVerificationId",
        "شناسه استعلام معتبر نیست.");
}
