
using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Domain.Roles;
namespace OrderPro.Modules.Identity.Domain.Users;

public static class UserErrors
{
    public static readonly Error RegistrationPersistenceConflict = Error.Conflict(
        "Registration.ConcurrencyConflict", "وضعیت ثبت نام تغییر کرده است. دوباره تلاش کنید.");

    public static Error NotFound(Guid userId) =>
        Error.NotFound("Users.NotFound", $"The user with the identifier {userId} not found");

    public static Error AccountNotActive =>
        Error.Problem("Users.AccountNotActive", "حساب کاربری شما فعال نیست. لطفاً با پشتیبانی تماس بگیرید.");

    public static Error NotFound(string identityId) =>
        Error.NotFound("Users.NotFound", $"The user with the IDP identifier {identityId} not found");

    public static Error NotFoundByMobile =>
        Error.NotFound("Users.NotFound","این شماره موبایل در سیستم ثبت نشده است.");

    public static readonly Error RegistrationRequired = Error.Conflict(
        "Registration.Required", "برای این شماره، ثبت نام مشتری را تکمیل کنید.");

    public static Error EmailAlreadyExists(string email) =>
        Error.Conflict("Users.EmailAlreadyExists", $"The user with the email '{email}' already exists");

    public static Error MobileAlreadyExists(string mobile) =>
        Error.Conflict("Users.MobileAlreadyExists", $"The user with the mobile '{mobile}' already exists");

    public static Error UsernameAlreadyExists(string username) =>
        Error.Conflict("Users.UsernameAlreadyExists", $"The user with the username '{username}' already exists");

    public static Error EmptyUsernameOrPassword =>
        Error.NotFound("Authentication.EmptyCredentials", "Username or password nannot be empty");

    public static Error InvalidCredentials =>
        Error.NotFound("Authentication.InvalidCredentials", "نام کاربری یا کلمه عبور اشتباه است.");

    public static Error RoleIsRequired => Error.Problem("Users.RoleIsRequired", "At least one role must be assigned to the user");
    public static Error RolesNotFound(List<int> roleIds) => Error.NotFound("Users.RolesNotFound", $"The following roles were not found: {string.Join(", ", roleIds)}");
    public static Error RoleNotFound(int roleId) => Error.NotFound("Users.RoleNotFound", $"The role with the identifier {roleId} was not found");

    public static readonly Error ProductCategoryAlreadyAssigned =
        Error.Conflict("Users.ProductCategoryAlreadyAssigned", "The product category is already assigned to the user");

    public static readonly Error InvalidProductCategories =
        Error.Problem("Users.InvalidProductCategories", "At least one product category is required");

    public static readonly Error ProductCategoryNotAssigned =
        Error.NotFound("Users.ProductCategoryNotAssigned", "The product category is not assigned to the user");

    public static readonly Error ProductCategoryCatalogUnavailable =
        Error.Problem("Users.ProductCategoryCatalogUnavailable", "Product category names could not be loaded");

    public static readonly Error InvalidCursor =
        Error.Problem("Users.InvalidCursor", "Cursor value is invalid.");

    public static readonly Error InvalidSearchRole =
        Error.Problem("Users.InvalidSearchRole", "Role filter must be admin, customer, driver, or visitor");
}
