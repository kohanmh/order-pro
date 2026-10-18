namespace OrderPro.Modules.Assistant.Application.Abstractions.Safety;

public interface IAssistantOutbound
{
    Task NotifyOrderPlacedAsync(Guid userId, string ordersText, string bearer, CancellationToken cancellationToken);

    Task NotifyVisitFollowupAsync(Guid userId, string templateKey, string bearer, CancellationToken cancellationToken);
}
