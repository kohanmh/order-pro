using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Brands.Queries.GetAdminBrands;
using OrderPro.Modules.Catalog.Domain.Brands;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries.GetAdminBrand;

internal sealed class GetAdminBrandQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetAdminBrandQuery, BrandAdminResponse>
{
    public async Task<Result<BrandAdminResponse>> Handle(
        GetAdminBrandQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                b.Id,
                b.Name,
                b.Slug,
                b.LatinName,
                b.ImagePath,
                b.Priority,
                b.IsActive,
                b.IsFavourite,
                b.CreatedAtUtc,
                b.RowVersion
            FROM [catalog].Brands AS b
            WHERE b.Id = @Id;
            """;

        BrandRow? row = await connection.QuerySingleOrDefaultAsync<BrandRow>(sql, new { request.Id });
        if (row is null)
        {
            return Result.Failure<BrandAdminResponse>(BrandErrors.NotFound(request.Id));
        }

        return new BrandAdminResponse(
            row.Id,
            row.Name,
            row.Slug,
            row.LatinName,
            storage.ToPublicPath(row.ImagePath),
            row.Priority,
            row.IsActive,
            row.IsFavourite,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion));
    }

    private sealed record BrandRow(
        Guid Id,
        string Name,
        string Slug,
        string LatinName,
        string ImagePath,
        int Priority,
        bool IsActive,
        bool IsFavourite,
        DateTime CreatedAtUtc,
        byte[] RowVersion);
}
