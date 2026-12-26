using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.Application.Export.Queries;
using OrderPro.Modules.Customers.Application.Export.Queries.ExportCustomersMasterData;

namespace OrderPro.Modules.Customers.Infrastructure.Export;

internal sealed class ExportQueryRepository(IDapperQueryExecutor<CustomersQueryModule> executor) : IExportQueryRepository
{
    public Task<IReadOnlyList<CountryExportRow>> GetCountriesForExportAsync(CancellationToken cancellationToken)
    {
        const string sql =
            "SELECT Code, Name, IsActive FROM [customers].Countries ORDER BY Code;";

        return executor.QueryAsync<CountryExportRow>(QueryConsistency.Eventual, "Customers.GetCountriesForExport", sql, null, cancellationToken);
    }

    public Task<IReadOnlyList<ProvinceExportRow>> GetProvincesForExportAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT p.Code, p.Name, c.Code AS CountryCode, p.IsActive
            FROM [customers].Provinces AS p
            INNER JOIN [customers].Countries AS c ON c.Id = p.CountryId
            ORDER BY c.Code, p.Code;
            """;

        return executor.QueryAsync<ProvinceExportRow>(QueryConsistency.Eventual, "Customers.GetProvincesForExport", sql, null, cancellationToken);
    }

    public Task<IReadOnlyList<CityExportRow>> GetCitiesForExportAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT ci.Code, ci.Name, p.Code AS ProvinceCode, ci.IsActive
            FROM [customers].Cities AS ci
            INNER JOIN [customers].Provinces AS p ON p.Id = ci.ProvinceId
            ORDER BY p.Code, ci.Code;
            """;

        return executor.QueryAsync<CityExportRow>(QueryConsistency.Eventual, "Customers.GetCitiesForExport", sql, null, cancellationToken);
    }

    public Task<IReadOnlyList<CustomerCategoryExportRow>> GetCustomerCategoriesForExportAsync(CancellationToken cancellationToken)
    {
        const string sql =
            "SELECT Slug, Name, Color, SortOrder, IsActive FROM [customers].CustomerCategories ORDER BY SortOrder, Name;";

        return executor.QueryAsync<CustomerCategoryExportRow>(QueryConsistency.Eventual, "Customers.GetCustomerCategoriesForExport", sql, null, cancellationToken);
    }

    public Task<IReadOnlyList<StoreCategoryExportRow>> GetStoreCategoriesForExportAsync(CancellationToken cancellationToken)
    {
        const string sql =
            "SELECT Name, DiscountPercent, IsDefault, SortOrder FROM [customers].StoreCategories ORDER BY SortOrder, Name;";

        return executor.QueryAsync<StoreCategoryExportRow>(QueryConsistency.Eventual, "Customers.GetStoreCategoriesForExport", sql, null, cancellationToken);
    }

    public Task<IReadOnlyList<CustomerExportRow>> GetCustomersForExportAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Code, Name, Phone, NationalCode, EconomicCode, CreditLimit, IsActive
            FROM [customers].Customers
            WHERE IsDeleted = 0
            ORDER BY Code;
            """;

        return executor.QueryAsync<CustomerExportRow>(QueryConsistency.Eventual, "Customers.GetCustomersForExport", sql, null, cancellationToken);
    }

    public Task<IReadOnlyList<StoreExportRow>> GetStoresForExportAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT s.Code, s.Name, c.Code AS CustomerCode, s.Phone, s.IsActive
            FROM [customers].Stores AS s
            INNER JOIN [customers].Customers AS c ON c.Id = s.CustomerId
            WHERE c.IsDeleted = 0
            ORDER BY c.Code, s.Code;
            """;

        return executor.QueryAsync<StoreExportRow>(QueryConsistency.Eventual, "Customers.GetStoresForExport", sql, null, cancellationToken);
    }

    public Task<IReadOnlyList<StoreVendorBranchExportRow>> GetStoreVendorBranchesForExportAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT s.Code AS StoreCode, CONVERT(nvarchar(36), svb.VendorId) AS VendorId,
                   CONVERT(nvarchar(36), svb.VendorBranchId) AS VendorBranchId
            FROM [customers].StoreVendorBranches AS svb
            INNER JOIN [customers].Stores AS s ON s.Id = svb.StoreId
            INNER JOIN [customers].Customers AS c ON c.Id = s.CustomerId
            WHERE c.IsDeleted = 0
            ORDER BY s.Code;
            """;

        return executor.QueryAsync<StoreVendorBranchExportRow>(QueryConsistency.Eventual, "Customers.GetStoreVendorBranchesForExport", sql, null, cancellationToken);
    }
}
