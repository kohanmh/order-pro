namespace OrderPro.Modules.Assistant.Application.Abstractions.Safety;

public interface IAssistantAnalytics
{
    Task RecordToolAsync(
        string toolName,
        string argumentsJson,
        string resultJson,
        Guid userId,
        Guid customerId,
        Guid storeId,
        string bearer,
        CancellationToken cancellationToken);
}
