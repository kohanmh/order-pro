using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.DiscountAudienceDirectory;

internal sealed class AudienceDirectoryQueryHandler(IAudienceDirectoryQueryRepository repository)
    : IQueryHandler<AudienceDirectoryQuery, IReadOnlyList<AudienceDirectoryRow>>
{
    public async Task<Result<IReadOnlyList<AudienceDirectoryRow>>> Handle(AudienceDirectoryQuery request, CancellationToken cancellationToken) =>
        Result.Success(await repository.ReadAsync(request, cancellationToken));
}

internal interface IAudienceDirectoryQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<AudienceDirectoryRow>> ReadAsync(AudienceDirectoryQuery request, CancellationToken cancellationToken);
}
