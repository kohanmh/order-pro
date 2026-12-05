using OrderPro.Modules.Finance.Domain.Wallets;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletById;

internal sealed class GetWalletByIdQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetWalletByIdQuery, WalletResponse>
{
    public async Task<Result<WalletResponse>> Handle(
        GetWalletByIdQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT Id, CustomerId, BalanceMinorUnits, IsActive
            FROM [finance].Wallets
            WHERE Id = @Id
            """;
        WalletResponse? row = await connection.QuerySingleOrDefaultAsync<WalletResponse>(new CommandDefinition(
            sql,
            new { request.Id }, cancellationToken: cancellationToken));
        return row is null
            ? Result.Failure<WalletResponse>(WalletErrors.NotFound(request.Id))
            : row;
    }
}
