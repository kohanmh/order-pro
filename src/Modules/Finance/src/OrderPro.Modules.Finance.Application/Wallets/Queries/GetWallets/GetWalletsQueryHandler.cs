using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWallets;

internal sealed class GetWalletsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetWalletsQuery, FinancePageResponse<WalletResponse>>
{
    public async Task<Result<FinancePageResponse<WalletResponse>>> Handle(
        GetWalletsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        int limit = FinanceLimit.Clamp(request.Limit);
        Guid after = FinanceLimit.Cursor(request.Cursor);
        const string sql =
            """
            SELECT TOP (@Take) Id, CustomerId, BalanceMinorUnits, IsActive
            FROM [finance].Wallets
            WHERE Id > @After AND (@CustomerId IS NULL OR CustomerId = @CustomerId)
            ORDER BY Id
            """;
        List<WalletResponse> rows = (await connection.QueryAsync<WalletResponse>(sql, new
        {
            Take = limit + 1,
            After = after,
            request.CustomerId
        })).AsList();
        return FinancePage.Create(rows, limit, x => x.Id);
    }
}
