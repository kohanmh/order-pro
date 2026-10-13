namespace OrderPro.Modules.SalesAi.Application.Abstractions.Notification;

public interface IVisitSmsClient
{
    Task<bool> EnqueueAsync(
        Guid userId,
        string message,
        string idempotencyKey,
        CancellationToken cancellationToken = default);
}
