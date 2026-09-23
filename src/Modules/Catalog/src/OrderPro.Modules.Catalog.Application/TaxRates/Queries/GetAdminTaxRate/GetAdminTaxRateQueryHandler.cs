using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRates;
using OrderPro.Modules.Catalog.Domain.TaxRates;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRate;

internal sealed class GetAdminTaxRateQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminTaxRateQuery, TaxRateAdminResponse>
{
    public async Task<Result<TaxRateAdminResponse>> Handle(
        GetAdminTaxRateQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                t.[Id],
                t.[Name],
                t.[Percent],
                t.[IsDefault],
                t.[IsActive],
                t.[CreatedAtUtc],
                t.[RowVersion]
            FROM [catalog].TaxRates AS t
            WHERE t.[Id] = @Id;
            """;

        TaxRateRow? row = await connection.QuerySingleOrDefaultAsync<TaxRateRow>(sql, new { request.Id });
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
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion));
    }

    private sealed record TaxRateRow(
        Guid Id,
        string Name,
        decimal Percent,
        bool IsDefault,
        bool IsActive,
        DateTime CreatedAtUtc,
        byte[] RowVersion);
}
