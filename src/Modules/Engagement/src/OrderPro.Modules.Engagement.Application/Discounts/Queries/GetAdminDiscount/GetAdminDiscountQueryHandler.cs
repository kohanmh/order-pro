using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscount;

internal sealed class GetAdminDiscountQueryHandler(
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminDiscountQuery, GetAdminDiscountResponse>
{
    public async Task<Result<GetAdminDiscountResponse>> Handle(
        GetAdminDiscountQuery request,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT d.Id, d.Name, d.Code, d.Category, d.ValueKind, d.Value,
                   d.MinimumCartAmount, d.MaximumDiscountAmount, d.MinimumQuantity,
                   d.IsExclusive, d.RequiresCode, d.Priority, d.UsageLimit,
                   d.MaximumDiscountedQuantity, d.QuantityUnit, d.PaymentMethodId,
                   d.StartsAtUtc, d.EndsAtUtc, d.IsActive, d.RowVersion
            FROM [engagement].Discounts AS d
            WHERE d.Id = @Id AND (@Category IS NULL OR d.Category = @Category);

            SELECT p.ProductId AS Id, p.Quantity
            FROM [engagement].DiscountProducts AS p WHERE p.DiscountId = @Id;

            SELECT t.CategoryId AS Id
            FROM [engagement].DiscountCatalogCategories AS t WHERE t.DiscountId = @Id;

            SELECT t.CustomerId AS Id
            FROM [engagement].DiscountCustomers AS t WHERE t.DiscountId = @Id;

            SELECT t.CustomerCategoryId AS Id
            FROM [engagement].DiscountCustomerCategories AS t WHERE t.DiscountId = @Id;

            SELECT t.StoreCategoryId AS Id
            FROM [engagement].DiscountStoreCategories AS t WHERE t.DiscountId = @Id;

            SELECT t.VendorId AS Id
            FROM [engagement].DiscountVendors AS t WHERE t.DiscountId = @Id;

            SELECT t.MinQuantity, t.MaxQuantity, t.MinAmount, t.MaxAmount, t.Value
            FROM [engagement].DiscountTiers AS t
            WHERE t.DiscountId = @Id
            ORDER BY t.MinQuantity, t.MinAmount, t.Id;
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        using SqlMapper.GridReader results = await connection.QueryMultipleAsync(
            sql,
            new { request.Id, Category = request.Category?.ToString() });

        DiscountAdminDetailDataRow? row = await results.ReadSingleOrDefaultAsync<DiscountAdminDetailDataRow>();
        if (row is null)
        {
            return Result.Failure<GetAdminDiscountResponse>(DiscountErrors.NotFound(request.Id));
        }

        List<GetAdminDiscountProductResponse> products = (await results.ReadAsync<GetAdminDiscountProductResponse>()).AsList();
        Guid[] categoryIds = (await results.ReadAsync<DiscountAdminIdRow>()).Select(x => x.Id).ToArray();
        Guid[] customerIds = (await results.ReadAsync<DiscountAdminIdRow>()).Select(x => x.Id).ToArray();
        Guid[] customerCategoryIds = (await results.ReadAsync<DiscountAdminIdRow>()).Select(x => x.Id).ToArray();
        Guid[] storeCategoryIds = (await results.ReadAsync<DiscountAdminIdRow>()).Select(x => x.Id).ToArray();
        List<GetAdminDiscountVendorResponse> vendors = (await results.ReadAsync<GetAdminDiscountVendorResponse>()).AsList();
        List<GetAdminDiscountTierResponse> tiers = (await results.ReadAsync<GetAdminDiscountTierResponse>()).AsList();

        string targetingJson = JsonSerializer.Serialize(new
        {
            categoryIds,
            productIds = products.Select(x => x.Id),
            customerIds,
            customerCategoryIds,
            storeCategoryIds,
            vendorIds = vendors.Select(x => x.Id)
        });

        return new GetAdminDiscountResponse(
            row.Id,
            row.Name,
            row.Code,
            row.Category,
            row.ValueKind,
            row.Value,
            row.MinimumCartAmount,
            row.MaximumDiscountAmount,
            row.MinimumQuantity,
            row.IsExclusive,
            row.RequiresCode,
            row.Priority,
            row.UsageLimit,
            row.MaximumDiscountedQuantity,
            row.QuantityUnit,
            row.PaymentMethodId,
            row.StartsAtUtc,
            row.EndsAtUtc,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion ?? []),
            targetingJson,
            products,
            vendors,
            tiers);
    }
}

internal sealed class DiscountAdminDetailDataRow
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string ValueKind { get; init; } = string.Empty;
    public decimal Value { get; init; }
    public decimal MinimumCartAmount { get; init; }
    public decimal MaximumDiscountAmount { get; init; }
    public int MinimumQuantity { get; init; }
    public bool IsExclusive { get; init; }
    public bool RequiresCode { get; init; }
    public int Priority { get; init; }
    public int UsageLimit { get; init; }
    public int MaximumDiscountedQuantity { get; init; }
    public string QuantityUnit { get; init; } = string.Empty;
    public Guid? PaymentMethodId { get; init; }
    public DateTime? StartsAtUtc { get; init; }
    public DateTime? EndsAtUtc { get; init; }
    public bool IsActive { get; init; }
    public byte[] RowVersion { get; init; } = [];
}

internal sealed class DiscountAdminIdRow
{
    public Guid Id { get; init; }
}

