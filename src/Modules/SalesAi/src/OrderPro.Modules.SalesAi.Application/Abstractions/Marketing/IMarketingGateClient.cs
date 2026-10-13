namespace OrderPro.Modules.SalesAi.Application.Abstractions.Marketing;

public interface IMarketingGateClient
{
    Task<bool> CanSendVisitSmsAsync(Guid userId, CancellationToken cancellationToken = default);
}
