namespace OrderPro.Modules.Assistant.Application.Abstractions.Directory;

public interface IAssistantDirectoryClient
{
    Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds,
        string bearer,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string>> GetStoreNamesAsync(
        IReadOnlyList<Guid> storeIds,
        string bearer,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyList<Guid> userIds,
        string bearer,
        CancellationToken cancellationToken);
}
