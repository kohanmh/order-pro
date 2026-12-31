using OrderPro.Modules.Finance.Domain.Wallets;

namespace OrderPro.Modules.Finance.Application.Wallets.Queries.GetWalletById;

internal sealed class GetWalletByIdQueryHandler(IGetWalletByIdReadRepository repository)
    : IQueryHandler<GetWalletByIdQuery, WalletResponse>
{
    public async Task<Result<WalletResponse>> Handle(
        GetWalletByIdQuery request,
        CancellationToken cancellationToken)
    {
        WalletResponse? row = await repository.FindAsync(new { request.Id }, cancellationToken);

        if (row is null)
        {
            Result.Failure<WalletResponse>(WalletErrors.NotFound(request.Id));
        }
        return row;
    }
}

internal interface IGetWalletByIdReadRepository : OrderPro.BuildingBlocks.Application.Data.IQueryRepository
{
    Task<WalletResponse?> FindAsync(object parameters, CancellationToken cancellationToken);
}
