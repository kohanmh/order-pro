using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Customers;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProduct;

internal sealed class GetAdminProductQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IAudienceCategoryLookupClient audienceLookup,
    IStorageProvider storage)
    : IQueryHandler<GetAdminProductQuery, ProductAdminDetailResponse>
{
    public async Task<Result<ProductAdminDetailResponse>> Handle(
        GetAdminProductQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                p.Id,
                p.Name,
                p.Slug,
                p.Sku,
                p.Barcode,
                p.BrandId,
                p.TaxRateId,
                p.Description,
                p.Unit,
                p.MinOrderQuantity,
                p.MaxOrderQuantity,
                p.PackSize,
                p.PiecesPerCarton,
                p.BasePrice,
                p.ConsumerPrice,
                p.IsActive,
                p.IsFeatured,
                p.SortOrder,
                p.OutsourceId,
                p.CreatedAtUtc,
                p.UpdatedAtUtc,
                p.RowVersion,
                b.Name AS BrandName,
                t.Name AS TaxRateName
            FROM [catalog].Products AS p
            LEFT JOIN [catalog].Brands AS b ON b.Id = p.BrandId
            LEFT JOIN [catalog].TaxRates AS t ON t.Id = p.TaxRateId
            WHERE p.Id = @Id;
            """;

        DetailRow? row = await connection.QuerySingleOrDefaultAsync<DetailRow>(sql, new { request.Id });
        if (row is null)
        {
            return Result.Failure<ProductAdminDetailResponse>(ProductErrors.NotFound(request.Id));
        }

        const string categorySql =
            """
            SELECT c.Id, c.Name
            FROM [catalog].ProductCategories AS pc
            INNER JOIN [catalog].Categories AS c ON c.Id = pc.CategoryId
            WHERE pc.ProductId = @Id
            ORDER BY c.Name;
            """;

        List<ProductAdminNamedRef> productCategories =
            (await connection.QueryAsync<ProductAdminNamedRef>(categorySql, new { request.Id })).AsList();

        const string audienceSql =
            """
            SELECT Kind, AudienceId
            FROM [catalog].ProductAudienceRestrictions
            WHERE ProductId = @Id;
            """;

        List<AudienceRow> audienceRows =
            (await connection.QueryAsync<AudienceRow>(audienceSql, new { request.Id })).AsList();

        Guid[] customerCategoryIds = [.. audienceRows
            .Where(item => item.Kind == "CustomerCategory")
            .Select(item => item.AudienceId)
            .Distinct()];
        Guid[] storeCategoryIds = [.. audienceRows
            .Where(item => item.Kind == "StoreCategory")
            .Select(item => item.AudienceId)
            .Distinct()];

        IReadOnlyDictionary<Guid, string> customerNames =
            await audienceLookup.GetCustomerCategoryNamesAsync(customerCategoryIds, cancellationToken);
        IReadOnlyDictionary<Guid, string> storeNames =
            await audienceLookup.GetStoreCategoryNamesAsync(storeCategoryIds, cancellationToken);

        Dictionary<Guid, ProductEffectiveTaxResponse> effectiveTaxes = await ProductEffectiveTaxLoader.LoadAsync(
            connection,
            [new ProductTaxInput(row.Id, row.TaxRateId, [.. productCategories.Select(item => item.Id)])]);

        const string imageSql =
            """
            SELECT [Id], [ImagePath], [AltText], [IsPrimary], [SortOrder]
            FROM [catalog].ProductImages
            WHERE [ProductId] = @Id AND [IsArchived] = 0
            ORDER BY [SortOrder] ASC, [Id] ASC;
            """;

        List<ProductImageCardResponse> images = (await connection.QueryAsync<ProductImageCardResponse>(
            imageSql,
            new { request.Id })).AsList();
        images = [.. images.Select(image => image with { ImagePath = storage.ToPublicPath(image.ImagePath) })];

        return new ProductAdminDetailResponse(
            row.Id,
            row.Name,
            row.Slug,
            row.Sku,
            row.Barcode ?? string.Empty,
            row.Description ?? string.Empty,
            row.Unit,
            row.MinOrderQuantity,
            row.MaxOrderQuantity,
            row.PackSize,
            row.PiecesPerCarton,
            row.BasePrice,
            row.ConsumerPrice,
            row.IsActive,
            row.IsFeatured,
            row.SortOrder,
            row.OutsourceId,
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []),
            row.BrandId is Guid brandId
                ? new ProductAdminNamedRef(brandId, row.BrandName ?? string.Empty)
                : null,
            row.TaxRateId is Guid taxRateId
                ? new ProductAdminNamedRef(taxRateId, row.TaxRateName ?? string.Empty)
                : null,
            productCategories,
            MapNamed(customerCategoryIds, customerNames),
            MapNamed(storeCategoryIds, storeNames),
            row.BrandId,
            row.TaxRateId,
            [.. productCategories.Select(item => item.Id)],
            customerCategoryIds,
            storeCategoryIds,
            effectiveTaxes.GetValueOrDefault(row.Id),
            images);
    }

    private static ProductAdminNamedRef[] MapNamed(
        IReadOnlyList<Guid> ids,
        IReadOnlyDictionary<Guid, string> names) =>
        ids.Select(id => new ProductAdminNamedRef(
            id,
            names.TryGetValue(id, out string? name) ? name : string.Empty)).ToArray();

    private sealed record DetailRow(
        Guid Id,
        string Name,
        string Slug,
        string Sku,
        string? Barcode,
        Guid? BrandId,
        Guid? TaxRateId,
        string? Description,
        string Unit,
        int MinOrderQuantity,
        int MaxOrderQuantity,
        int PackSize,
        int PiecesPerCarton,
        decimal BasePrice,
        decimal ConsumerPrice,
        bool IsActive,
        bool IsFeatured,
        int SortOrder,
        string? OutsourceId,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        byte[] RowVersion,
        string? BrandName,
        string? TaxRateName);

    private sealed record AudienceRow(string Kind, Guid AudienceId);
}
