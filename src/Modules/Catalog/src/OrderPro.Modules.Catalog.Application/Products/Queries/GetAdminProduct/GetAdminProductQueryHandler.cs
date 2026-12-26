using OrderPro.Modules.Catalog.Domain.Products;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProduct;

internal sealed class GetAdminProductQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerDirectoryApi customerApi,
    IStorageProvider storage)
    : IQueryHandler<GetAdminProductQuery, ProductAdminDetailResponse>
{
    public async Task<Result<ProductAdminDetailResponse>> Handle(
        GetAdminProductQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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
                p.IsActive,
                p.IsFeatured,
                p.SortOrder,
                p.OutsourceId,
                p.VendorID AS VendorId,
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

        DetailRow? row = await connection.QuerySingleOrDefaultAsync<DetailRow>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<ProductAdminDetailResponse>(ProductErrors.NotFound(request.Id));
        }

        const string categorySql =
            """
            SELECT
                c.Id AS Id,
                c.Name AS Name,
                CASE
                    WHEN p.Id IS NULL
                        OR p.Id = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE p.Id
                END AS ParentId,
                p.Name AS ParentName,
                CASE
                    WHEN gp.Id IS NULL
                        OR gp.Id = CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000')
                    THEN NULL
                    ELSE gp.Id
                END AS GrandparentId,
                gp.Name AS GrandparentName
            FROM [catalog].ProductCategories AS pc
            INNER JOIN [catalog].Categories AS c ON c.Id = pc.CategoryId
            LEFT JOIN [catalog].Categories AS p ON p.Id = c.ParentId
            LEFT JOIN [catalog].Categories AS gp ON gp.Id = p.ParentId
            WHERE pc.ProductId = @Id
            ORDER BY c.Name;
            """;

        List<CategoryChainRow> categoryChains =
            (await connection.QueryAsync<CategoryChainRow>(new CommandDefinition(categorySql, new { request.Id }, cancellationToken: cancellationToken))).AsList();
        // Assigned leaf ids stay on categoryIds for write/hydrate; productCategories
        // expands L1 → L2 → L3 so admin detail shows the full selected path.
        Guid[] assignedCategoryIds = [.. categoryChains.Select(item => item.Id).Distinct()];
        List<ProductAdminNamedRef> productCategories = ExpandCategoryPath(categoryChains);

        const string audienceSql =
            """
            SELECT Kind, AudienceId
            FROM [catalog].ProductAudienceRestrictions
            WHERE ProductId = @Id;
            """;

        List<AudienceRow> audienceRows =
            (await connection.QueryAsync<AudienceRow>(new CommandDefinition(audienceSql, new { request.Id }, cancellationToken: cancellationToken))).AsList();

        Guid[] customerCategoryIds = [.. audienceRows
            .Where(item => item.Kind == "CustomerCategory")
            .Select(item => item.AudienceId)
            .Distinct()];
        Guid[] storeCategoryIds = [.. audienceRows
            .Where(item => item.Kind == "StoreCategory")
            .Select(item => item.AudienceId)
            .Distinct()];

        IReadOnlyDictionary<Guid, string> customerNames =
            await customerApi.GetCustomerCategoryNamesAsync(customerCategoryIds, cancellationToken);
        IReadOnlyDictionary<Guid, string> storeNames =
            await customerApi.GetStoreCategoryNamesAsync(storeCategoryIds, cancellationToken);

        Dictionary<Guid, ProductEffectiveTaxResponse> effectiveTaxes = await ProductEffectiveTaxLoader.LoadAsync(
            connection,
            [new ProductTaxInput(row.Id, row.TaxRateId, assignedCategoryIds)],
            cancellationToken);

        const string imageSql =
            """
            SELECT [Id], [ImagePath], [AltText], [IsPrimary], [SortOrder]
            FROM [catalog].ProductImages
            WHERE [ProductId] = @Id AND [IsArchived] = 0
            ORDER BY [SortOrder] ASC, [Id] ASC;
            """;

        List<ProductImageCardResponse> images = (await connection.QueryAsync<ProductImageCardResponse>(new CommandDefinition(
            imageSql,
            new { request.Id }, cancellationToken: cancellationToken))).AsList();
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
            effectiveTaxes.GetValueOrDefault(row.Id),
            images,
            row.VendorId);
    }

    private static List<ProductAdminNamedRef> ExpandCategoryPath(IReadOnlyList<CategoryChainRow> chains)
    {
        var path = new List<ProductAdminNamedRef>();
        var seen = new HashSet<Guid>();

        void Add(Guid? id, string? name)
        {
            if (id is not Guid value || value == Guid.Empty || !seen.Add(value))
            {
                return;
            }

            path.Add(new ProductAdminNamedRef(value, name ?? string.Empty));
        }

        foreach (CategoryChainRow chain in chains)
        {
            // Root → mid → leaf (سطح یک، دو، سه)
            Add(chain.GrandparentId, chain.GrandparentName);
            Add(chain.ParentId, chain.ParentName);
            Add(chain.Id, chain.Name);
        }

        return path;
    }

    private static ProductAdminNamedRef[] MapNamed(
        IReadOnlyList<Guid> ids,
        IReadOnlyDictionary<Guid, string> names) =>
        ids.Select(id => new ProductAdminNamedRef(
            id,
            names.TryGetValue(id, out string? name) ? name : string.Empty)).ToArray();

    private sealed record CategoryChainRow(
        Guid Id,
        string Name,
        Guid? ParentId,
        string? ParentName,
        Guid? GrandparentId,
        string? GrandparentName);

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
        bool IsActive,
        bool IsFeatured,
        int SortOrder,
        string? OutsourceId,
        Guid? VendorId,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        byte[] RowVersion,
        string? BrandName,
        string? TaxRateName);

    private sealed record AudienceRow(string Kind, Guid AudienceId);
}
