using OrderPro.Modules.Ordering.Application.Intelligence.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceCarts;

internal sealed class GetIntelligenceCartsQueryHandler(IIntelligenceQueryRepository repository)
    : IQueryHandler<GetIntelligenceCartsQuery, IReadOnlyList<IntelligenceCartResponse>>
{
    public async Task<Result<IReadOnlyList<IntelligenceCartResponse>>> Handle(
        GetIntelligenceCartsQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        return Result.Success(await repository.GetIntelligenceCartsAsync(request.CustomerId, search, cancellationToken));
    }
}
