using OrderPro.Modules.Finance.Domain.CreditAccounts;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccountById;

internal sealed class GetCreditAccountByIdQueryHandler(IGetCreditAccountByIdReadRepository repository)
    : IQueryHandler<GetCreditAccountByIdQuery, CreditAccountResponse>
{
    public async Task<Result<CreditAccountResponse>> Handle(
        GetCreditAccountByIdQuery request,
        CancellationToken cancellationToken)
    {
        Row? row = await repository.FindAsync(new { request.Id }, cancellationToken);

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

    internal sealed record Row(
        Guid Id,
        Guid CustomerId,
        long LimitMinorUnits,
        long CommittedMinorUnits,
        long ReservedMinorUnits);
}

internal interface IGetCreditAccountByIdReadRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<GetCreditAccountByIdQueryHandler.Row?> FindAsync(object parameters, CancellationToken cancellationToken);
    Task<CreditAccountResponse?> FindByCustomerAsync(Guid customerId, CancellationToken cancellationToken);
}
