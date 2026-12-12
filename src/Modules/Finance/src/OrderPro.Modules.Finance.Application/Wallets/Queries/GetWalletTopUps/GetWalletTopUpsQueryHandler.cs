using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUps;

internal sealed class GetWalletTopUpsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetWalletTopUpsQuery, PaginatedResult<WalletTopUpResponse>>
{
    public async Task<Result<PaginatedResult<WalletTopUpResponse>>> Handle(
        GetWalletTopUpsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);
        string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim();

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string baseSql =
            """
            FROM [finance].WalletTopUpRequests
            WHERE (@Status IS NULL OR Status = @Status)
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { Status = status }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                [Id]               AS {nameof(Row.Id)}, 
                [CustomerId]       AS {nameof(Row.CustomerId)}, 
                [AmountMinorUnits] AS {nameof(Row.AmountMinorUnits)}, 
                [ReferenceNumber]  AS {nameof(Row.ReferenceNumber)}, 
                [ReceiptObjectKey] AS {nameof(Row.ReceiptObjectKey)}, 
                [Status]           AS {nameof(Row.Status)},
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
            Status = status,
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
                false))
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
        byte[] RowVersion);
}
