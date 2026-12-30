using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

internal static class AdminDiscountScopes
{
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
        var rows = await connection.QueryAsync<ScopeRow>(new CommandDefinition(
            sql, new { Ids = JsonSerializer.Serialize(ids) }, cancellationToken: cancellationToken));
        return rows.GroupBy(x => x.Id).Select(group =>
        {
            Guid[] Read(string kind) => group.Where(x => x.Kind == kind && x.Target.HasValue)
                .Select(x => x.Target.GetValueOrDefault()).Distinct().ToArray();
            return new DiscountScope(group.Key, Read("v"), Read("c"), Read("g"), Read("s"));
        }).ToArray();
    }

    private sealed class ScopeRow
    {
        public Guid Id { get; init; }
        public Guid? Target { get; init; }
        public string Kind { get; init; } = "";
    }
}
