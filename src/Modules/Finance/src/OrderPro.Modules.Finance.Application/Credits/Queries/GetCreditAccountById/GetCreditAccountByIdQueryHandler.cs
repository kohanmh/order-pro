using OrderPro.Modules.Finance.Domain.CreditAccounts;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccountById;

internal sealed class GetCreditAccountByIdQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCreditAccountByIdQuery, CreditAccountResponse>
{
    public async Task<Result<CreditAccountResponse>> Handle(
        GetCreditAccountByIdQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            $"""
            SELECT 
                [Id] AS {nameof(Row.Id)}, 
                [CustomerId] AS {nameof(Row.CustomerId)}, 
                [LimitMinorUnits] AS {nameof(Row.LimitMinorUnits)}, 
                [CommittedMinorUnits] AS {nameof(Row.CommittedMinorUnits)}, 
                [ReservedMinorUnits] AS {nameof(Row.ReservedMinorUnits)}
            FROM [finance].CreditAccounts
            WHERE [Id] = @Id
            """;
        Row? row = await connection.QuerySingleOrDefaultAsync<Row>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));

        if (row is null)
        {
            return Result.Failure<CreditAccountResponse>(CreditErrors.NotFound(request.Id));
        }
        return new CreditAccountResponse(
            row.Id,
            row.CustomerId,
            row.LimitMinorUnits,
            row.CommittedMinorUnits,
            row.ReservedMinorUnits,
            row.LimitMinorUnits - row.CommittedMinorUnits - row.ReservedMinorUnits);
    }

    private sealed record Row(
        Guid Id,
        Guid CustomerId,
        long LimitMinorUnits,
        long CommittedMinorUnits,
        long ReservedMinorUnits);
}
