

namespace OrderPro.Modules.Ordering.Application.Abstractions.Identity;

public sealed record UserDirectoryItem(Guid Id, string FirstName, string LastName, string Mobile);

public interface IUserDirectoryClient
{
    Task<IReadOnlyDictionary<Guid, UserDirectoryItem>> GetByIdsAsync(
        IReadOnlyList<Guid> userIds,
        string accessToken,
        CancellationToken cancellationToken);
}
