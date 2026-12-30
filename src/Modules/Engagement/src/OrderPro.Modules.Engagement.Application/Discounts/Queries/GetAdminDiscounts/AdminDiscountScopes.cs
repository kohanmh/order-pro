using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

internal static class AdminDiscountScopes
{
    internal sealed record Summary(Guid Id, Guid[] Vendors, bool IsPublic);
    private sealed record SummaryRow(Guid Id, Guid? VendorId, bool IsPublic);

    internal static async Task<Summary[]> LoadSummariesAsync(
        DbConnection connection, IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT d.Id, v.VendorId, CAST(CASE WHEN
                EXISTS (SELECT 1 FROM [engagement].DiscountCustomers c WHERE c.DiscountId = d.Id)
                OR EXISTS (SELECT 1 FROM [engagement].DiscountCustomerCategories g WHERE g.DiscountId = d.Id)
                OR EXISTS (SELECT 1 FROM [engagement].DiscountStoreCategories s WHERE s.DiscountId = d.Id)
                THEN 0 ELSE 1 END AS bit) AS IsPublic
            FROM OPENJSON(@Ids) WITH (Id uniqueidentifier '$') d
            LEFT JOIN [engagement].DiscountVendors v ON v.DiscountId = d.Id;
            """;
        IEnumerable<SummaryRow> rows = await connection.QueryAsync<SummaryRow>(new CommandDefinition(
            sql, new { Ids = JsonSerializer.Serialize(ids) }, cancellationToken: cancellationToken));
        return rows.GroupBy(x => x.Id).Select(group => new Summary(
            group.Key,
            group.Select(x => x.VendorId).OfType<Guid>().Distinct().ToArray(),
            group.First().IsPublic)).ToArray();
    }

    internal static async Task<DiscountScope[]> LoadAsync(
        DbConnection connection, IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT d.Id, v.VendorId AS Target, 'v' AS Kind
            FROM OPENJSON(@Ids) WITH (Id uniqueidentifier '$') d
            LEFT JOIN [engagement].DiscountVendors v ON v.DiscountId = d.Id
            UNION ALL
            SELECT d.Id, c.CustomerId, 'c' FROM OPENJSON(@Ids) WITH (Id uniqueidentifier '$') d
            JOIN [engagement].DiscountCustomers c ON c.DiscountId = d.Id
            UNION ALL
            SELECT d.Id, g.CustomerCategoryId, 'g' FROM OPENJSON(@Ids) WITH (Id uniqueidentifier '$') d
            JOIN [engagement].DiscountCustomerCategories g ON g.DiscountId = d.Id
            UNION ALL
            SELECT d.Id, s.StoreCategoryId, 's' FROM OPENJSON(@Ids) WITH (Id uniqueidentifier '$') d
            JOIN [engagement].DiscountStoreCategories s ON s.DiscountId = d.Id;
            """;
        IEnumerable<ScopeRow> rows = await connection.QueryAsync<ScopeRow>(new CommandDefinition(
            sql, new { Ids = JsonSerializer.Serialize(ids) }, cancellationToken: cancellationToken));
        return rows.GroupBy(x => x.Id).Select(group =>
        {
            Guid[] Read(string kind) => group.Where(x => x.Kind == kind && x.Target.HasValue)
                .Select(x => x.Target.GetValueOrDefault()).Distinct().ToArray();
            return new DiscountScope(group.Key, Read("v"), Read("c"), Read("g"), Read("s"));
        }).ToArray();
    }

    private sealed record ScopeRow(Guid Id, Guid? Target, string Kind);
}
