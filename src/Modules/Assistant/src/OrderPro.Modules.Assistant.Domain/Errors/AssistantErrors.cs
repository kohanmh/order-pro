using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Domain;

public static class AssistantErrors
{
    public static readonly Error Invalid = Error.Problem("Assistant.Invalid", "The assistant request is invalid");
    public static readonly Error NotFound = Error.NotFound("Assistant.NotFound", "The assistant record was not found");
    public static readonly Error CheckoutFailed = Error.Problem("Assistant.CheckoutFailed", "Ordering checkout did not accept the request");
    public static readonly Error ProviderUnavailable = Error.Failure("Assistant.ProviderUnavailable", "LLM provider is not configured");
    public static readonly Error ProviderTimeout = Error.Failure("Assistant.ProviderTimeout", "LLM provider timed out");
    public static readonly Error ConversationBusy = Error.Conflict("Assistant.ConversationBusy", "Conversation is busy processing another turn");
    public static readonly Error LeaseLost = Error.Conflict("Assistant.LeaseLost", "Conversation lease was lost");
    public static readonly Error IdempotencyConflict = Error.Conflict("Assistant.IdempotencyConflict", "Idempotency key was reused with a different message");
    public static readonly Error RateLimited = Error.Problem("Assistant.RateLimited", "Assistant rate limit exceeded");
    public static readonly Error ScopeMismatch = Error.Problem("Assistant.ScopeMismatch", "Conversation scope does not match the request");
    public static readonly Error UnknownTool = Error.Problem("Assistant.UnknownTool", "Unknown assistant tool");
    public static readonly Error ToolDenied = Error.Problem("Assistant.ToolDenied", "Tool call was denied for this scope");
    public static readonly Error DependencyUnavailable = Error.Failure(
        "Assistant.DependencyUnavailable",
        "An optional assistant dependency was unavailable");
    public static readonly Error PreviewInvalid = Error.Problem("Assistant.PreviewInvalid", "Checkout preview token is invalid or expired");
    public static readonly Error PaymentMethodRequired = Error.Problem("Assistant.PaymentMethodRequired", "A valid payment method is required to confirm checkout");
    public static readonly Error DeliveryMethodRequired = Error.Problem("Assistant.DeliveryMethodRequired", "A valid delivery method is required to confirm checkout");
    public static readonly Error VendorBranchRequired = Error.Problem("Assistant.VendorBranchRequired", "A vendor branch is required to preview or confirm one basket");
    public static readonly Error Forbidden = Error.Problem("Assistant.Forbidden", "Assistant admin permission is required");
    public static readonly Error Disabled = Error.Problem("Assistant.Disabled", "The sales assistant is disabled");
    public static readonly Error MemoryConfirmationConflict = Error.Conflict(
        "Assistant.MemoryConfirmationConflict",
        "This preference changed after it was shown; review the new value and confirm again");
}
