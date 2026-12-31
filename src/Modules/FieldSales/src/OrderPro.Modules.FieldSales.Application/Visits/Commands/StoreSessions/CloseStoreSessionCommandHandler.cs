using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.StoreSessions;

internal sealed class CloseStoreSessionCommandHandler(ICacheService cache) : ICommandHandler<CloseStoreSessionCommand>
{
    public async Task<Result> Handle(CloseStoreSessionCommand request, CancellationToken cancellationToken)
    {
        if (request.Handle.Length == 64 && request.Handle.All(Uri.IsHexDigit))
        {
            await cache.RemoveAsync(VisitorStoreSessionContract.CacheKey(request.Handle), cancellationToken);
        }

        return Result.Success();
    }
}
