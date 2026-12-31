using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Credits;
using OrderPro.Modules.Finance.Application.Credits.Queries;

namespace OrderPro.Modules.Finance.Infrastructure.Credits.Queries;

internal sealed class CreditHistoryQueryRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : ICreditHistoryQueryRepository
{
    public Task<IReadOnlyList<CreditLedgerResponse>> LedgerAsync(Guid? customerId, string? search, Guid after, int take, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT TOP (@Take)
                [Id] AS {nameof(CreditLedgerResponse.Id)},
                [CustomerId] AS {nameof(CreditLedgerResponse.CustomerId)},
                [ReservationId] AS {nameof(CreditLedgerResponse.ReservationId)},
                [OrderId] AS {nameof(CreditLedgerResponse.OrderId)},
                [Operation] AS {nameof(CreditLedgerResponse.Operation)},
                [AmountMinorUnits] AS {nameof(CreditLedgerResponse.AmountMinorUnits)},
                [OccurredAtUtc] AS {nameof(CreditLedgerResponse.OccurredAtUtc)}
            FROM [finance].[CreditLedger]
            WHERE [Id] > @After
              AND (@CustomerId IS NULL OR [CustomerId] = @CustomerId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), [Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [CustomerId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [ReservationId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [OrderId]) LIKE N'%' + @Search + N'%'
                    OR ISNULL([Operation], N'') LIKE N'%' + @Search + N'%'
                  )
            ORDER BY [Id];
            """;
        return executor.QueryAsync<CreditLedgerResponse>(QueryConsistency.Strong, "finance.GetCreditLedger", sql,
            new { CustomerId = customerId, Search = search, After = after, Take = take }, cancellationToken);
    }

    public Task<IReadOnlyList<CreditReservationResponse>> ReservationsAsync(Guid? accountId, string? status, string? search, Guid after, int take, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT TOP (@Take)
                [Id] AS {nameof(CreditReservationResponse.Id)},
                [AccountId] AS {nameof(CreditReservationResponse.AccountId)},
                [OrderId] AS {nameof(CreditReservationResponse.OrderId)},
                [AmountMinorUnits] AS {nameof(CreditReservationResponse.AmountMinorUnits)},
                [Status] AS {nameof(CreditReservationResponse.Status)}
            FROM [finance].[CreditReservations]
            WHERE [Id] > @After
              AND (@AccountId IS NULL OR [AccountId] = @AccountId)
              AND (@Status IS NULL OR [Status] = @Status)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), [Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [AccountId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), [OrderId]) LIKE N'%' + @Search + N'%'
                    OR ISNULL([Status], N'') LIKE N'%' + @Search + N'%'
                  )
            ORDER BY [Id];
            """;
        return executor.QueryAsync<CreditReservationResponse>(QueryConsistency.Strong, "finance.GetCreditReservations", sql,
            new { AccountId = accountId, Status = status, Search = search, After = after, Take = take }, cancellationToken);
    }
}
