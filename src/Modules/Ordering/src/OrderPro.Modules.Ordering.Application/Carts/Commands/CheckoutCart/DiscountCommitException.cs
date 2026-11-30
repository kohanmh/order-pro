namespace OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;

public sealed class DiscountCommitException(string errorCode, bool isTerminal)
    : Exception($"Discount reservation commit failed: {errorCode}")
{
    public string ErrorCode { get; } = errorCode;
    public bool IsTerminal { get; } = isTerminal;
}
