using OrderPro.Modules.Finance.Domain.Wallets;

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
            $"""
            SELECT 
                [Id] AS {nameof(WalletResponse.Id)}, 
                [CustomerId] AS {nameof(WalletResponse.CustomerId)}, 
                [BalanceMinorUnits] AS {nameof(WalletResponse.BalanceMinorUnits)}, 
                [IsActive] AS {nameof(WalletResponse.IsActive)}
            FROM [finance].Wallets
            WHERE [Id] = @Id
            """;
        WalletResponse? row = await connection.QuerySingleOrDefaultAsync<WalletResponse>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));

        if (row is null)
        {
            Result.Failure<WalletResponse>(WalletErrors.NotFound(request.Id));
        }
        return row;
    }
}
