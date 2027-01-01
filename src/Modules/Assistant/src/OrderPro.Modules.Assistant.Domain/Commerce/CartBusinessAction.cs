namespace OrderPro.Modules.Assistant.Domain;

public readonly record struct CartToolAttempt(bool Succeeded, bool Replayed, string ResultJson);

public readonly record struct BusinessActionResult(
    BusinessActionStatus Status,
    string? ErrorCode,
    string? ErrorMessage,
    bool Replayed)
{
    public static BusinessActionResult None { get; } = new(BusinessActionStatus.None, null, null, false);

    public static BusinessActionResult Success(bool replayed = false) =>
        new(BusinessActionStatus.Succeeded, null, null, replayed);

    public static BusinessActionResult Rejected(string code, string reason) =>
        new(BusinessActionStatus.Failed, code, reason, false);
}

public static class CartBusinessAction
{
    public const string AddProductFailed = "Cart.AddProductFailed";
    public const string ToolTimeout = "Cart.ToolTimeout";
    public const string AuthorizationFailed = "Cart.AuthorizationFailed";
    public const string InventoryFailed = "Cart.InventoryFailed";
    public const string ValidationFailed = "Cart.ValidationFailed";

    public static BusinessActionResult Resolve(IReadOnlyList<CartToolAttempt> attempts)
    {
        if (attempts.Count == 0)
        {
            return BusinessActionResult.None;
        }

        for (int index = attempts.Count - 1; index >= 0; index--)
        {
            if (attempts[index].Succeeded)
            {
                return BusinessActionResult.Success(attempts[index].Replayed);
            }
        }

        return ClassifyFailure(attempts[^1].ResultJson);
    }

    public static bool IsReplay(string? json) =>
        json?.Contains("\"replayed\":true", StringComparison.OrdinalIgnoreCase) == true;

    public static BusinessActionResult ClassifyFailure(string? json)
    {
        string text = json ?? string.Empty;
        if (Contains(text, "timeout") || Contains(text, "timed out") || Contains(text, "408"))
        {
            return Failed(ToolTimeout, "افزودن محصول به خاطر پایان مهلت ابزار انجام نشد.");
        }

        if (Contains(text, "inventory") || Contains(text, "موجودی"))
        {
            return Failed(InventoryFailed, "افزودن محصول به خاطر موجودی انجام نشد.");
        }

        if (Contains(text, "unauthorized")
            || Contains(text, "forbidden")
            || Contains(text, "authorization")
            || Contains(text, "401")
            || Contains(text, "403"))
        {
            return Failed(AuthorizationFailed, "افزودن محصول به خاطر مجوز انجام نشد.");
        }

        if (Contains(text, "validation") || Contains(text, "422"))
        {
            return Failed(ValidationFailed, "افزودن محصول به خاطر داده نامعتبر انجام نشد.");
        }

        return Failed(AddProductFailed, "افزودن محصول به سبد انجام نشد.");
    }

    private static BusinessActionResult Failed(string code, string message) =>
        new(BusinessActionStatus.Failed, code, message, false);

    private static bool Contains(string text, string value) =>
        text.Contains(value, StringComparison.OrdinalIgnoreCase);
}
