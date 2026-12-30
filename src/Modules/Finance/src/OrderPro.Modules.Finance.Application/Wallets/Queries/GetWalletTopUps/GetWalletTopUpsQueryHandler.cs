using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUps;

internal sealed class GetWalletTopUpsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customers)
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [finance].WalletTopUpRequests
            WHERE (@Status IS NULL OR Status = @Status)
              AND (@CreatedFromUtc IS NULL OR CreatedAtUtc >= @CreatedFromUtc)
              AND (@CreatedToUtc IS NULL OR CreatedAtUtc <= @CreatedToUtc)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), [Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [CustomerId]) LIKE N'%' + @Search + N'%'
                    OR [ReferenceNumber] LIKE N'%' + @Search + N'%'
                    OR [Status] LIKE N'%' + @Search + N'%'
                    OR ISNULL([ReviewNote], N'') LIKE N'%' + @Search + N'%'
                    OR (@HasCustomerMatch = 1 AND [CustomerId] IN @CustomerIds)
                  )
            """;

        var filter = new
        {
            Status = status,
            request.CreatedFromUtc,
            request.CreatedToUtc,
            Search = search,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty]
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            filter, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                [Id]               AS {nameof(Row.Id)}, 
                [CustomerId]       AS {nameof(Row.CustomerId)}, 
                [AmountMinorUnits] AS {nameof(Row.AmountMinorUnits)}, 
                [ReferenceNumber]  AS {nameof(Row.ReferenceNumber)}, 
                [ReceiptObjectKey] AS {nameof(Row.ReceiptObjectKey)}, 
                [Status]           AS {nameof(Row.Status)},
                [CreatedAtUtc]     AS {nameof(Row.CreatedAtUtc)},
                [ReviewedBy]       AS {nameof(Row.ReviewedBy)}, 
                [ReviewedAtUtc]    AS {nameof(Row.ReviewedAtUtc)}, 
                [ReviewNote]       AS {nameof(Row.ReviewNote)}, 
                [RowVersion]       AS {nameof(Row.RowVersion)}
            {baseSql}
            ORDER BY [CreatedAtUtc] DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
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
        List<Row> rows = (await connection.QueryAsync<Row>(new CommandDefinition(
            dataSql,
            parameters, cancellationToken: cancellationToken))).AsList();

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

    private sealed record Row(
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
