using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletLedger;

internal sealed class GetWalletLedgerQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetWalletLedgerQuery, FinancePageResponse<WalletLedgerResponse>>
{
    public async Task<Result<FinancePageResponse<WalletLedgerResponse>>> Handle(
        GetWalletLedgerQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int limit = FinanceLimit.Clamp(request.Limit);
        Guid after = FinanceLimit.Cursor(request.Cursor);
        const string sql =
            """
            SELECT TOP (@Take) Id, CustomerId, OrderId, Operation, AmountMinorUnits, OccurredAtUtc
            FROM [finance].WalletLedger
            WHERE Id > @After AND (@CustomerId IS NULL OR CustomerId = @CustomerId)
            ORDER BY Id
            """;
        List<WalletLedgerResponse> rows = (await connection.QueryAsync<WalletLedgerResponse>(new CommandDefinition(sql, new
        {
            Take = limit + 1,
            After = after,
            request.CustomerId
        }, cancellationToken: cancellationToken))).AsList();
        return FinancePage.Create(rows, limit, x => x.Id);
    }
}
