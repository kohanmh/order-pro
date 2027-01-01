using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Wallets;
using OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUps;
using static OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletTopUps.GetWalletTopUpsQueryHandler;

namespace OrderPro.Modules.Finance.Infrastructure.Wallets.Queries;

internal sealed class GetWalletTopUpsReadRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IGetWalletTopUpsReadRepository
{
    private const string BaseSql = """
        FROM [finance].WalletTopUpRequests
        WHERE (@Status IS NULL OR Status = @Status)
          AND (@CreatedFromUtc IS NULL OR [CreatedAtUtc] >= @CreatedFromUtc)
          AND (@CreatedToUtc IS NULL OR [CreatedAtUtc] <= @CreatedToUtc)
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

    private const string ReceiptSql = """
        SELECT TOP (1) CustomerId, RequestedBy, ReceiptObjectKey
        FROM [finance].WalletTopUpRequests
        """;

    public Task<WalletTopUpReceiptRow?> FindReceiptAsync(Guid topUpId, CancellationToken cancellationToken) =>
        executor.QuerySingleOrDefaultAsync<WalletTopUpReceiptRow>(QueryConsistency.Strong, "finance.WalletTopUp.ReceiptById",
            $"{ReceiptSql} WHERE Id = @topUpId;", new { topUpId }, cancellationToken);

    public Task<WalletTopUpReceiptRow?> FindReceiptByPathAsync(string receiptObjectKey, CancellationToken cancellationToken) =>
        executor.QuerySingleOrDefaultAsync<WalletTopUpReceiptRow>(QueryConsistency.Strong, "finance.WalletTopUp.ReceiptByPath",
            $"{ReceiptSql} WHERE ReceiptObjectKey = @receiptObjectKey;", new { receiptObjectKey }, cancellationToken);

    public Task<int> CountAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"SELECT COUNT(*) {BaseSql};";
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "finance.GetWalletTopUps.Count", sql, parameters, cancellationToken);
    }

    public Task<IReadOnlyList<GetWalletTopUpsQueryHandler.Row>> ListAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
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
                [CreatedAtUtc]     AS {nameof(Row.CreatedAtUtc)},
                [RowVersion]       AS {nameof(Row.RowVersion)}
            {BaseSql}
            ORDER BY [CreatedAtUtc] DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        return executor.QueryAsync<GetWalletTopUpsQueryHandler.Row>(QueryConsistency.Strong, "finance.GetWalletTopUps.List", sql, parameters, cancellationToken);
    }
}
