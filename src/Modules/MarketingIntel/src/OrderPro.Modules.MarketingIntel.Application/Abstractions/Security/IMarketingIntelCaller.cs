namespace OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;

public interface IMarketingIntelCaller
{
    bool IsAuthenticated { get; }
}
