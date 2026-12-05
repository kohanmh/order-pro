using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditReservations;

internal sealed class GetCreditReservationsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCreditReservationsQuery, FinancePageResponse<CreditReservationResponse>>
{
    public async Task<Result<FinancePageResponse<CreditReservationResponse>>> Handle(
        GetCreditReservationsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int limit = FinanceLimit.Clamp(request.Limit);
        Guid after = FinanceLimit.Cursor(request.Cursor);
        const string sql =
            """
            SELECT TOP (@Take) Id, AccountId, OrderId, AmountMinorUnits, Status
            FROM [finance].CreditReservations
            WHERE Id > @After
              AND (@AccountId IS NULL OR AccountId = @AccountId)
              AND (@Status IS NULL OR Status = @Status)
            ORDER BY Id
            """;
        List<Row> rows = (await connection.QueryAsync<Row>(new CommandDefinition(sql, new
        {
            Take = limit + 1,
            After = after,
            request.AccountId,
            Status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim()
        }, cancellationToken: cancellationToken))).AsList();
        return FinancePage.Create(
            rows.Select(x => new CreditReservationResponse(x.Id, x.AccountId, x.OrderId, x.AmountMinorUnits, x.Status)).ToList(),
            limit,
            x => x.Id);
    }

    private sealed record Row(Guid Id, Guid AccountId, Guid OrderId, long AmountMinorUnits, string Status);
}
