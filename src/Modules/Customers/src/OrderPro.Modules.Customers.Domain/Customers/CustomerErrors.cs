using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Customers;

public static class CustomerErrors
{
    public static Error NotFound(Guid customerId) =>
        Error.NotFound("Customers.NotFound", $"The customer with the identifier {customerId} was not found");

    public static Error NationalCodeAlreadyExists(string nationalCode) =>
        Error.Conflict(
            "Customers.NationalCodeAlreadyExists",
            $"The national code '{nationalCode}' is already in use by another customer");

    public static Error CodeAlreadyExists(string code) =>
        Error.Conflict(
            "Customers.CodeAlreadyExists",
            $"The code '{code}' is already in use by another customer");

    public static readonly Error NegativeCreditLimit =
        Error.Problem("Customers.NegativeCreditLimit", "Credit limit cannot be negative");

    public static readonly Error CreditLimitBelowUsed =
        Error.Problem("Customers.CreditLimitBelowUsed", "Credit limit cannot be lower than used credit");

    public static readonly Error InsufficientCredit =
        Error.Problem("Customers.InsufficientCredit", "Insufficient customer credit");

    public static readonly Error ReleasedAmountExceedsUsed =
        Error.Problem("Customers.ReleasedAmountExceedsUsed", "Released amount exceeds used credit");

    public static readonly Error InvalidCreditMutation =
        Error.Problem("Customers.InvalidCreditMutation", "Unsupported credit mutation type");

    public static readonly Error AdjustmentDescriptionRequired =
        Error.Problem("Customers.AdjustmentDescriptionRequired", "A description is required for credit adjustment");

    public static readonly Error CreditMutationAmountMustBePositive =
        Error.Problem("Customers.CreditMutationAmountMustBePositive", "Credit mutation amount must be positive");

    public static readonly Error CreditBalanceUnchanged =
        Error.Problem("Customers.CreditBalanceUnchanged", "New credit balance equals the current balance");

    public static readonly Error IdempotencyKeyRequired =
        Error.Problem("Customers.IdempotencyKeyRequired", "Idempotency key is required");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Customers.IdempotencyConflict", "Idempotency key belongs to another payload");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Customers.ConcurrencyConflict", "Customer changed since it was loaded");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Customers.InvalidRowVersion", "Invalid row version");

    public static readonly Error InvalidCategories =
        Error.Problem("Customers.InvalidCategories", "یک یا چند دسته مشتری معتبر نیستند");

    public static readonly Error CategoryAlreadyAssigned =
        Error.Conflict("Customers.CategoryAlreadyAssigned", "This category is already assigned to the customer");

    public static readonly Error CategoryNotAssigned =
        Error.NotFound("Customers.CategoryNotAssigned", "This category is not assigned to the customer");

    public static Error StoreAccessGrantNotFound(Guid grantId) =>
        Error.NotFound(
            "Customers.StoreAccessGrantNotFound",
            $"The store access grant with the identifier {grantId} was not found");

    public static Error MembershipNotFound(Guid membershipId) =>
        Error.NotFound(
            "Customers.MembershipNotFound",
            $"The customer membership with the identifier {membershipId} was not found");

    public static readonly Error CreditIdempotencyConflict =
        Error.Conflict("Customers.CreditIdempotencyConflict", "Idempotency key belongs to another customer");

    public static readonly Error InvalidCursor =
        Error.Problem("Customers.InvalidCursor", "Cursor value is invalid.");

    public static readonly Error CodeImmutable =
        Error.Problem("Customers.CodeImmutable", "Customer code cannot be changed after create");

    public static readonly Error NotDeleted =
        Error.Problem("Customers.NotDeleted", "Customer is not archived");

    public static readonly Error AlreadyDeleted =
        Error.Conflict("Customers.AlreadyDeleted", "Customer is already archived");

    public static readonly Error InvalidPaymentMethods =
        Error.Problem("Customers.InvalidPaymentMethods", "One or more payment methods are invalid or inactive");

    public static readonly Error InvalidDeliveryMethods =
        Error.Problem("Customers.InvalidDeliveryMethods", "One or more delivery methods are invalid or inactive");

    public static readonly Error OrderingMethodsUnavailable =
        Error.Failure("Customers.OrderingMethodsUnavailable", "Ordering methods could not be validated");

    public static readonly Error EmptySelection =
        Error.Problem("Customers.EmptySelection", "Select at least one customer");

    public static readonly Error IdRequired =
        Error.Problem("Customers.IdRequired", "Customer id is required");

    public static readonly Error CodeRequired =
        Error.Problem("Customers.CodeRequired", "Customer code is required");

    public static readonly Error InvalidSortField =
        Error.Problem("Customers.InvalidSortField", "Invalid customer sort field");

    public static readonly Error InvalidSortDirection =
        Error.Problem("Customers.InvalidSortDirection", "Sort direction must be asc or desc");
}
