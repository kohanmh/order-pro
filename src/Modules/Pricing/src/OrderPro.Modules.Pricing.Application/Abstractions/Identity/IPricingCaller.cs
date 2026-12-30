namespace OrderPro.Modules.Pricing.Application.Abstractions.Identity;

internal interface IPricingCaller
{
    bool IsAuthenticated { get; }
    bool HasPermission(string permission);
}
