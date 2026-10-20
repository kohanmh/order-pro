using System.Text.RegularExpressions;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Methods;

public static class MethodErrors
{
    public static Error NotFound(Guid methodId) =>
        Error.NotFound("OrderMethods.NotFound", $"The method with the identifier {methodId} was not found");

    public static readonly Error IdentifiersRequired =
        Error.Problem("OrderMethods.IdentifiersRequired", "Method identifiers are required");

    public static readonly Error InvalidCode =
        Error.Problem("OrderMethods.InvalidCode", "Method code is invalid");

    public static readonly Error InvalidConfiguration =
        Error.Problem("OrderMethods.InvalidConfiguration", "Method configuration is invalid");

    public static readonly Error DefaultMustBeActive =
        Error.Problem("OrderMethods.DefaultMustBeActive", "default_method_must_be_active");

    public static readonly Error DefaultCannotArchive =
        Error.Problem("OrderMethods.DefaultCannotArchive", "default_method_cannot_archive");

    public static readonly Error FundingConflict =
        Error.Problem("OrderMethods.FundingConflict", "payment_method_funding_conflict");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("OrderMethods.CodeAlreadyExists", "Method code already exists");

    public static readonly Error KindInvalid =
        Error.Problem("OrderMethods.KindInvalid", "Method kind is invalid");

    public static readonly Error InvalidCursor =
        Error.Problem("OrderMethods.InvalidCursor", "Cursor value is invalid.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("OrderMethods.ConcurrencyConflict", "Method changed since it was loaded");

    public static readonly Error Conflict =
        Error.Conflict("OrderMethods.Conflict", "Method could not be saved");

    public static readonly Error CodeImmutable =
        Error.Problem("OrderMethods.CodeImmutable", "method_code_is_immutable");
}

internal static partial class MethodRules
{
    public static Result ValidateCode(string code)
    {
        if (!CodePattern().IsMatch(code) || code.Length > 100)
        {
            return Result.Failure(MethodErrors.InvalidCode);
        }

        return Result.Success();
    }

    public static Result ValidateConfiguration(string name, int sortOrder, bool isDefault, bool isActive)
    {
        if (name.Length is 0 or > 150 || sortOrder < 0)
        {
            return Result.Failure(MethodErrors.InvalidConfiguration);
        }

        if (isDefault && !isActive)
        {
            return Result.Failure(MethodErrors.DefaultMustBeActive);
        }

        return Result.Success();
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9_-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();
}
