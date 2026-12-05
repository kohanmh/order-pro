using OrderPro.Modules.Finance.Domain.CreditAccounts;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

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
            """
            SELECT Id, CustomerId, LimitMinorUnits, CommittedMinorUnits, ReservedMinorUnits
            FROM [finance].CreditAccounts
            WHERE Id = @Id
            """;
        Row? row = await connection.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        return row is null
            ? Result.Failure<CreditAccountResponse>(CreditErrors.NotFound(request.Id))
            : new CreditAccountResponse(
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
