using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.Application.Geography.Queries;
using OrderPro.Modules.Customers.Application.Geography.Cities.Queries.GetCities;

using CityProvince = OrderPro.Modules.Customers.Application.Geography.Cities.Queries.GetCities.ProvinceResponse;
using CountryPageItem = OrderPro.Modules.Customers.Application.Geography.Countries.Queries.GetCountries.CountryResponse;
using ProvinceCountry = OrderPro.Modules.Customers.Application.Geography.Provinces.Queries.GetProvinces.CountryResponse;
using ProvincePageItem = OrderPro.Modules.Customers.Application.Geography.Provinces.Queries.GetProvinces.ProvinceResponse;

namespace OrderPro.Modules.Customers.Infrastructure.Geography;

internal sealed class GeographyQueryRepository(IDapperQueryExecutor<CustomersQueryModule> executor) : IGeographyQueryRepository
{
    public Task<(int TotalCount, IReadOnlyList<CountryPageItem> Items)> GetCountryPageAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [customers].Countries AS c
            WHERE (
                @Search IS NULL
                OR @Search = N''
                OR LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(c.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
            )
            """;

        const string dataSql =
            $"""
            SELECT
                c.[Id],
                c.[Name],
                c.[Code],
                c.[IsActive]
            {baseSql}
            ORDER BY c.[Name] ASC, c.[Id] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new { Search = search, Offset = (page - 1L) * pageSize, PageSize = pageSize };
        const string sql = $"SELECT COUNT(*) {baseSql};{dataSql}";
        return executor.QueryPageAsync<CountryPageItem>(QueryConsistency.Eventual, "Customers.GetCountryPage", sql, parameters, cancellationToken);
    }

    public async Task<(int TotalCount, IReadOnlyList<CityResponse> Items)> GetCityPageAsync(
        int? countryId,
        int? provinceId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [customers].Cities AS c
            LEFT JOIN [customers].Provinces AS p ON c.ProvinceId = p.Id
            WHERE (@ProvinceId IS NULL OR c.ProvinceId = @ProvinceId)
              AND (@CountryId IS NULL OR p.CountryId = @CountryId)
              AND (
                @Search IS NULL
                OR @Search = N''
                OR LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(20), c.[Id]) LIKE N'%' + @Search + N'%'
                OR LOWER(ISNULL(p.[Name], N'')) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(20), p.[Id]) LIKE N'%' + @Search + N'%'
              )
            """;

        const string dataSql =
            $"""
            SELECT
                c.[Id],
                c.[Name],
                p.[Id],
                p.[Name]
            {baseSql}
            ORDER BY c.[Name] ASC, c.[Id] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new { CountryId = countryId, ProvinceId = provinceId, Search = search, Offset = (page - 1L) * pageSize, PageSize = pageSize };
        int totalCount = await executor.ExecuteScalarAsync<int>(
            QueryConsistency.Eventual, "Customers.GetCityPage", $"SELECT COUNT(*) {baseSql};", parameters, cancellationToken);
        IReadOnlyList<CityResponse> items = await executor.QueryMappedAsync<CityResponse, CityProvince, CityResponse>(
            QueryConsistency.Eventual, "Customers.GetCityPage", dataSql, parameters,
            static (city, province) => new CityResponse
            {
                Id = city.Id,
                Name = city.Name,
                Province = province
            },
            "Id", cancellationToken);
        return (totalCount, items);
    }

    public async Task<(int TotalCount, IReadOnlyList<ProvincePageItem> Items)> GetProvincePageAsync(
        int? countryId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [customers].Provinces AS p
            LEFT JOIN [customers].Countries AS c ON p.CountryId = c.Id
            WHERE (@CountryId IS NULL OR p.CountryId = @CountryId)
              AND (
                @Search IS NULL
                OR @Search = N''
                OR LOWER(p.[Name]) LIKE N'%' + LOWER(@Search) + N'%'
                OR LOWER(p.[Code]) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(20), p.[Id]) LIKE N'%' + @Search + N'%'
                OR LOWER(ISNULL(c.[Name], N'')) LIKE N'%' + LOWER(@Search) + N'%'
                OR CONVERT(nvarchar(20), c.[Id]) LIKE N'%' + @Search + N'%'
              )
            """;

        const string dataSql =
            $"""
            SELECT
                p.[Id],
                p.[Name],
                p.[Code],
                c.[Id],
                c.[Name]
            {baseSql}
            ORDER BY p.[Name] ASC, p.[Id] ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new { CountryId = countryId, Search = search, Offset = (page - 1L) * pageSize, PageSize = pageSize };
        int totalCount = await executor.ExecuteScalarAsync<int>(
            QueryConsistency.Eventual, "Customers.GetProvincePage", $"SELECT COUNT(*) {baseSql};", parameters, cancellationToken);
        IReadOnlyList<ProvincePageItem> items = await executor.QueryMappedAsync<ProvincePageItem, ProvinceCountry, ProvincePageItem>(
            QueryConsistency.Eventual, "Customers.GetProvincePage", dataSql, parameters,
            static (province, country) => new ProvincePageItem
            {
                Id = province.Id,
                Name = province.Name,
                Code = province.Code,
                Country = country
            },
            "Id", cancellationToken);
        return (totalCount, items);
    }
}
