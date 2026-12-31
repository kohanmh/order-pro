namespace OrderPro.Modules.Ordering.Application.Abstractions.Identity;

internal interface IOrderingCaller
{
    bool CanReadOrders { get; }
}
