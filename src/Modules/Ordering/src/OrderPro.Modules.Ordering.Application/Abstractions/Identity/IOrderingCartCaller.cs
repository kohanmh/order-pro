namespace OrderPro.Modules.Ordering.Application.Abstractions.Identity;

internal interface IOrderingCartCaller
{
    Task<OrderingCartCallerIdentity?> AuthorizeAsync(CancellationToken cancellationToken);
}