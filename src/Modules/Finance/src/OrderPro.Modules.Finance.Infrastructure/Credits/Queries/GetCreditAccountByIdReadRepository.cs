using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Application.Credits;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccountById;
using static OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccountById.GetCreditAccountByIdQueryHandler;

namespace OrderPro.Modules.Finance.Infrastructure.Credits.Queries;

internal sealed class GetCreditAccountByIdReadRepository(IDapperQueryExecutor<FinanceQueryModule> executor) : IGetCreditAccountByIdReadRepository
{
    public Task<CreditAccountResponse?> FindByCustomerAsync(Guid customerId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (1) Id, CustomerId, LimitMinorUnits, CommittedMinorUnits, ReservedMinorUnits,
                LimitMinorUnits - CommittedMinorUnits - ReservedMinorUnits AS AvailableMinorUnits
            FROM [finance].CreditAccounts
            WHERE CustomerId = @customerId;
            """;
        return executor.QuerySingleOrDefaultAsync<CreditAccountResponse>(QueryConsistency.Strong,
            "finance.CreditAccount.ByCustomer", sql, new { customerId }, cancellationToken);
    }

    public Task<GetCreditAccountByIdQueryHandler.Row?> FindAsync(object parameters, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                [Id] AS {nameof(Row.Id)},
                [CustomerId] AS {nameof(Row.CustomerId)},
                [LimitMinorUnits] AS {nameof(Row.LimitMinorUnits)},
                [CommittedMinorUnits] AS {nameof(Row.CommittedMinorUnits)},
                [ReservedMinorUnits] AS {nameof(Row.ReservedMinorUnits)}
            FROM [finance].CreditAccounts
            WHERE [Id] = @Id
            """;
        return executor.QuerySingleOrDefaultAsync<GetCreditAccountByIdQueryHandler.Row>(QueryConsistency.Strong, "finance.GetCreditAccountById.Find", sql, parameters, cancellationToken);
    }
}
