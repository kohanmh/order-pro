using System.Data.Common;
using System.Globalization;
using System.Text;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Export.Queries.ExportCustomersMasterData;

internal sealed class ExportCustomersMasterDataQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ExportCustomersMasterDataQuery, CustomersExportResponse>
{
    public async Task<Result<CustomersExportResponse>> Handle(
        ExportCustomersMasterDataQuery request,
        CancellationToken cancellationToken)
    {
        string resource = (request.Resource ?? string.Empty).Trim().ToLowerInvariant();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        (string header, IReadOnlyList<string> rows)? payload = resource switch
        {
            "countries" => await ExportCountries(connection, cancellationToken),
            "provinces" => await ExportProvinces(connection, cancellationToken),
            "cities" => await ExportCities(connection, cancellationToken),
            "customer-categories" => await ExportCustomerCategories(connection, cancellationToken),
            "store-categories" => await ExportStoreCategories(connection, cancellationToken),
            "customers" => await ExportCustomers(connection, cancellationToken),
            "stores" => await ExportStores(connection, cancellationToken),
            "store-vendor-branches" => await ExportStoreVendorBranches(connection, cancellationToken),
            _ => null
        };

        if (payload is null)
        {
            return Result.Failure<CustomersExportResponse>(
                Error.Problem("Customers.Export.UnknownResource", $"Unknown export resource '{request.Resource}'"));
        }

        var builder = new StringBuilder();
        builder.AppendLine(payload.Value.header);
        foreach (string row in payload.Value.rows)
        {
            builder.AppendLine(row);
        }

        return new CustomersExportResponse(resource, "csv", builder.ToString());
    }

    private static async Task<(string, IReadOnlyList<string>)> ExportCountries(DbConnection connection, CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT Code, Name, IsActive FROM [customers].Countries ORDER BY Code;";
        var rows = (await connection.QueryAsync(new CommandDefinition(sql, cancellationToken: cancellationToken)))
            .Select(x => $"{Csv(x.Code)},{Csv(x.Name)},{x.IsActive}")
            .ToList();
        return ("code,name,isActive", rows);
    }

    private static async Task<(string, IReadOnlyList<string>)> ExportProvinces(DbConnection connection, CancellationToken cancellationToken = default)
    {
        const string sql =
            """
            SELECT p.Code, p.Name, c.Code AS CountryCode, p.IsActive
            FROM [customers].Provinces AS p
            INNER JOIN [customers].Countries AS c ON c.Id = p.CountryId
            ORDER BY c.Code, p.Code;
            """;
        var rows = (await connection.QueryAsync(new CommandDefinition(sql, cancellationToken: cancellationToken)))
            .Select(x => $"{Csv(x.Code)},{Csv(x.Name)},{Csv(x.CountryCode)},{x.IsActive}")
            .ToList();
        return ("code,name,countryCode,isActive", rows);
    }

    private static async Task<(string, IReadOnlyList<string>)> ExportCities(DbConnection connection, CancellationToken cancellationToken = default)
    {
        const string sql =
            """
            SELECT ci.Code, ci.Name, p.Code AS ProvinceCode, ci.IsActive
            FROM [customers].Cities AS ci
            INNER JOIN [customers].Provinces AS p ON p.Id = ci.ProvinceId
            ORDER BY p.Code, ci.Code;
            """;
        var rows = (await connection.QueryAsync(new CommandDefinition(sql, cancellationToken: cancellationToken)))
            .Select(x => $"{Csv(x.Code)},{Csv(x.Name)},{Csv(x.ProvinceCode)},{x.IsActive}")
            .ToList();
        return ("code,name,provinceCode,isActive", rows);
    }

    private static async Task<(string, IReadOnlyList<string>)> ExportCustomerCategories(DbConnection connection, CancellationToken cancellationToken = default)
    {
        const string sql =
            "SELECT Slug, Name, Color, SortOrder, IsActive FROM [customers].CustomerCategories ORDER BY SortOrder, Name;";
        var rows = (await connection.QueryAsync(new CommandDefinition(sql, cancellationToken: cancellationToken)))
            .Select(x => $"{Csv(x.Slug)},{Csv(x.Name)},{Csv(x.Color)},{x.SortOrder},{x.IsActive}")
            .ToList();
        return ("slug,name,color,sortOrder,isActive", rows);
    }

    private static async Task<(string, IReadOnlyList<string>)> ExportStoreCategories(DbConnection connection, CancellationToken cancellationToken = default)
    {
        const string sql =
            "SELECT Name, DiscountPercent, IsDefault, SortOrder FROM [customers].StoreCategories ORDER BY SortOrder, Name;";
        var rows = (await connection.QueryAsync(new CommandDefinition(sql, cancellationToken: cancellationToken)))
            .Select(x =>
                $"{Csv(x.Name)},{Convert.ToString(x.DiscountPercent, CultureInfo.InvariantCulture)},{x.IsDefault},{x.SortOrder}")
            .ToList();
        return ("name,discountPercent,isDefault,sortOrder", rows);
    }

    private static async Task<(string, IReadOnlyList<string>)> ExportCustomers(DbConnection connection, CancellationToken cancellationToken = default)
    {
        const string sql =
            """
            SELECT Code, Name, Phone, NationalCode, EconomicCode, CreditLimit, IsActive
            FROM [customers].Customers
            WHERE IsDeleted = 0
            ORDER BY Code;
            """;
        var rows = (await connection.QueryAsync(new CommandDefinition(sql, cancellationToken: cancellationToken)))
            .Select(x =>
                $"{Csv(x.Code)},{Csv(x.Name)},{Csv(x.Phone)},{Csv(x.NationalCode)},{Csv(x.EconomicCode)},{Convert.ToString(x.CreditLimit, CultureInfo.InvariantCulture)},{x.IsActive}")
            .ToList();
        return ("code,name,phone,nationalCode,economicCode,creditLimit,isActive", rows);
    }

    private static async Task<(string, IReadOnlyList<string>)> ExportStores(DbConnection connection, CancellationToken cancellationToken = default)
    {
        const string sql =
            """
            SELECT s.Code, s.Name, c.Code AS CustomerCode, s.Phone, s.IsActive
            FROM [customers].Stores AS s
            INNER JOIN [customers].Customers AS c ON c.Id = s.CustomerId
            WHERE c.IsDeleted = 0
            ORDER BY c.Code, s.Code;
            """;
        var rows = (await connection.QueryAsync(new CommandDefinition(sql, cancellationToken: cancellationToken)))
            .Select(x => $"{Csv(x.Code)},{Csv(x.Name)},{Csv(x.CustomerCode)},{Csv(x.Phone)},{x.IsActive}")
            .ToList();
        return ("code,name,customerCode,phone,isActive", rows);
    }

    private static async Task<(string, IReadOnlyList<string>)> ExportStoreVendorBranches(DbConnection connection, CancellationToken cancellationToken = default)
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
        var rows = (await connection.QueryAsync(new CommandDefinition(sql, cancellationToken: cancellationToken)))
            .Select(x => $"{Csv(x.StoreCode)},{x.VendorId},{x.VendorBranchId}")
            .ToList();
        return ("storeCode,vendorId,vendorBranchId", rows);
    }

    private static string Csv(object? value)
    {
        string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        if (text.Contains('"') || text.Contains(',') || text.Contains('\n'))
        {
            return $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        return text;
    }
}
