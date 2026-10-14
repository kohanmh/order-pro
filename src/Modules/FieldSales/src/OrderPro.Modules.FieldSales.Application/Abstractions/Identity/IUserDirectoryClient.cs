namespace OrderPro.Modules.FieldSales.Application.Abstractions.Identity;

public interface IUserDirectoryClient
{
    Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyList<Guid> userIds,
        string accessToken,
        CancellationToken cancellationToken = default);
}
