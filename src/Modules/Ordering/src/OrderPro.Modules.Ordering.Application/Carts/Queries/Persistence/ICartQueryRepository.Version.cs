namespace OrderPro.Modules.Ordering.Application.Carts.Queries.Persistence;

internal partial interface ICartQueryRepository
{
    Task<byte[]?> GetOwnedVersionAsync(Guid cartId, Guid actorUserId, CancellationToken cancellationToken);
}
