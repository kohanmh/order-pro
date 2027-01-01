using OrderPro.Modules.SalesAi.Application.Abstractions.Marketing;

namespace OrderPro.Modules.SalesAi.Infrastructure.Http;

internal sealed class MarketingGateClient : IMarketingGateClient
{
    public Task<bool> CanSendVisitSmsAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(false);
}
