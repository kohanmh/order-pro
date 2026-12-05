using OrderPro.Modules.Catalog.Domain.Brands;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries.GetAdminBrand;

internal sealed class GetAdminBrandQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetAdminBrandQuery, BrandAdminDetailResponse>
{
    public async Task<Result<BrandAdminDetailResponse>> Handle(
        GetAdminBrandQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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

        BrandDetailRow? row = await connection.QuerySingleOrDefaultAsync<BrandDetailRow>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<BrandAdminDetailResponse>(BrandErrors.NotFound(request.Id));
        }

        return new BrandAdminDetailResponse(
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

    private sealed record BrandDetailRow(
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
