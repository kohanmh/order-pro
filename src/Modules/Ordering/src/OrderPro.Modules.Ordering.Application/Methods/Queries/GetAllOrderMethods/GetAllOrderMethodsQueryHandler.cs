using OrderPro.Modules.Ordering.Application.Methods.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Domain.Methods;

namespace OrderPro.Modules.Ordering.Application.Methods.Queries.GetAllOrderMethods;

internal sealed class GetAllOrderMethodsQueryHandler(IOrderMethodQueryRepository repository)
    : IQueryHandler<GetAllOrderMethodsQuery, IReadOnlyList<OrderMethodLookupResponse>>
{
    public async Task<Result<IReadOnlyList<OrderMethodLookupResponse>>> Handle(
        GetAllOrderMethodsQuery request,
        CancellationToken cancellationToken)
    {
        string kind = (request.Kind ?? string.Empty).Trim().ToLowerInvariant();
        if (kind is not ("payment" or "delivery"))
        {
            return Result.Failure<IReadOnlyList<OrderMethodLookupResponse>>(MethodErrors.KindInvalid);
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        return Result.Success(await repository.LookupAsync(kind, search, cancellationToken));
    }
}
