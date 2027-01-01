using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUps;

internal sealed class GetWalletTopUpsQueryHandler(
    IGetWalletTopUpsReadRepository repository,
    ICustomerDirectoryApi customers)
    : IQueryHandler<GetWalletTopUpsQuery, PaginatedResult<WalletTopUpResponse>>
{
    public async Task<Result<PaginatedResult<WalletTopUpResponse>>> Handle(
        GetWalletTopUpsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim();

        Guid[] matchedCustomerIds = [];
        if (search is not null)
        {
            matchedCustomerIds =
            [
                .. (await customers.SearchCustomerIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasCustomerMatch = matchedCustomerIds.Length > 0;

        var filter = new
        {
            Status = status,
            request.CreatedFromUtc,
            request.CreatedToUtc,
            Search = search,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty]
        };

        int totalCount = await repository.CountAsync(filter, cancellationToken);

        var parameters = new
        {
            filter.Status,
            filter.CreatedFromUtc,
            filter.CreatedToUtc,
            filter.Search,
            filter.HasCustomerMatch,
            filter.CustomerIds,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };
        var rows = (await repository.ListAsync(parameters, cancellationToken)).ToList();

        var mapped = rows
            .Select(x => new WalletTopUpResponse(
                x.Id,
                x.CustomerId,
                x.AmountMinorUnits,
                x.ReferenceNumber,
                x.ReceiptObjectKey,
                x.Status,
                x.ReviewedBy,
                x.ReviewedAtUtc,
                x.ReviewNote,
                Convert.ToBase64String(x.RowVersion),
                false,
                x.CreatedAtUtc))
            .ToList();

        return new PaginatedResult<WalletTopUpResponse>(mapped, page, pageSize, totalCount);
    }

    internal sealed record Row(
        Guid Id,
        Guid CustomerId,
        long AmountMinorUnits,
        string ReferenceNumber,
        string? ReceiptObjectKey,
        string Status,
        Guid? ReviewedBy,
        DateTime? ReviewedAtUtc,
        string ReviewNote,
        DateTime CreatedAtUtc,
        byte[] RowVersion);
}

internal interface IGetWalletTopUpsReadRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<WalletTopUpReceiptRow?> FindReceiptAsync(Guid topUpId, CancellationToken cancellationToken);
    Task<WalletTopUpReceiptRow?> FindReceiptByPathAsync(string receiptObjectKey, CancellationToken cancellationToken);
    Task<int> CountAsync(object parameters, CancellationToken cancellationToken);
    Task<IReadOnlyList<GetWalletTopUpsQueryHandler.Row>> ListAsync(object parameters, CancellationToken cancellationToken);
}

internal sealed record WalletTopUpReceiptRow(Guid CustomerId, Guid RequestedBy, string? ReceiptObjectKey);
