namespace OrderPro.Modules.SalesAi.Application.Abstractions.Identity;

public interface IUserDirectoryClient
{
    Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyList<Guid> userIds,
        CancellationToken cancellationToken = default);
}
