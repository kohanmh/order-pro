using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRates;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRate;

internal sealed class GetAdminTaxRateQueryHandler(ITaxRateQueryRepository repository)
    : IQueryHandler<GetAdminTaxRateQuery, TaxRateAdminResponse>
{
    public async Task<Result<TaxRateAdminResponse>> Handle(
        GetAdminTaxRateQuery request,
        CancellationToken cancellationToken)
    {

        TaxRateRow? row = await repository.GetAdminTaxRateAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<TaxRateAdminResponse>(TaxRateErrors.NotFound(request.Id));
        }

        return new TaxRateAdminResponse(
            row.Id,
            row.Name,
            row.Percent,
            row.IsDefault,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion));
    }

    internal sealed record TaxRateRow(
        Guid Id,
        string Name,
        decimal Percent,
        bool IsDefault,
        bool IsActive,
        byte[] RowVersion);
}
