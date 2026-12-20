using System.Globalization;
using System.Text;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Export.Queries.ExportCustomersMasterData;

internal sealed class ExportCustomersMasterDataQueryHandler(IExportQueryRepository repository)
    : IQueryHandler<ExportCustomersMasterDataQuery, CustomersExportResponse>
{
    public async Task<Result<CustomersExportResponse>> Handle(
        ExportCustomersMasterDataQuery request,
        CancellationToken cancellationToken)
    {
        string resource = (request.Resource ?? string.Empty).Trim().ToLowerInvariant();

        (string header, IReadOnlyList<string> rows)? payload = resource switch
        {
            "countries" => await ExportCountries(cancellationToken),
            "provinces" => await ExportProvinces(cancellationToken),
            "cities" => await ExportCities(cancellationToken),
            "customer-categories" => await ExportCustomerCategories(cancellationToken),
            "store-categories" => await ExportStoreCategories(cancellationToken),
            "customers" => await ExportCustomers(cancellationToken),
            "stores" => await ExportStores(cancellationToken),
            "store-vendor-branches" => await ExportStoreVendorBranches(cancellationToken),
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

    private async Task<(string, IReadOnlyList<string>)> ExportCountries(CancellationToken cancellationToken)
    {
        var rows = (await repository.GetCountriesForExportAsync(cancellationToken))
            .Select(x => $"{Csv(x.Code)},{Csv(x.Name)},{x.IsActive}")
            .ToList();
        return ("code,name,isActive", rows);
    }

    private async Task<(string, IReadOnlyList<string>)> ExportProvinces(CancellationToken cancellationToken)
    {
        var rows = (await repository.GetProvincesForExportAsync(cancellationToken))
            .Select(x => $"{Csv(x.Code)},{Csv(x.Name)},{Csv(x.CountryCode)},{x.IsActive}")
            .ToList();
        return ("code,name,countryCode,isActive", rows);
    }

    private async Task<(string, IReadOnlyList<string>)> ExportCities(CancellationToken cancellationToken)
    {
        var rows = (await repository.GetCitiesForExportAsync(cancellationToken))
            .Select(x => $"{Csv(x.Code)},{Csv(x.Name)},{Csv(x.ProvinceCode)},{x.IsActive}")
            .ToList();
        return ("code,name,provinceCode,isActive", rows);
    }

    private async Task<(string, IReadOnlyList<string>)> ExportCustomerCategories(CancellationToken cancellationToken)
    {
        var rows = (await repository.GetCustomerCategoriesForExportAsync(cancellationToken))
            .Select(x => $"{Csv(x.Slug)},{Csv(x.Name)},{Csv(x.Color)},{x.SortOrder},{x.IsActive}")
            .ToList();
        return ("slug,name,color,sortOrder,isActive", rows);
    }

    private async Task<(string, IReadOnlyList<string>)> ExportStoreCategories(CancellationToken cancellationToken)
    {
        var rows = (await repository.GetStoreCategoriesForExportAsync(cancellationToken))
            .Select(x =>
                $"{Csv(x.Name)},{Convert.ToString(x.DiscountPercent, CultureInfo.InvariantCulture)},{x.IsDefault},{x.SortOrder}")
            .ToList();
        return ("name,discountPercent,isDefault,sortOrder", rows);
    }

    private async Task<(string, IReadOnlyList<string>)> ExportCustomers(CancellationToken cancellationToken)
    {
        var rows = (await repository.GetCustomersForExportAsync(cancellationToken))
            .Select(x =>
                $"{Csv(x.Code)},{Csv(x.Name)},{Csv(x.Phone)},{Csv(x.NationalCode)},{Csv(x.EconomicCode)},{Convert.ToString(x.CreditLimit, CultureInfo.InvariantCulture)},{x.IsActive}")
            .ToList();
        return ("code,name,phone,nationalCode,economicCode,creditLimit,isActive", rows);
    }

    private async Task<(string, IReadOnlyList<string>)> ExportStores(CancellationToken cancellationToken)
    {
        var rows = (await repository.GetStoresForExportAsync(cancellationToken))
            .Select(x => $"{Csv(x.Code)},{Csv(x.Name)},{Csv(x.CustomerCode)},{Csv(x.Phone)},{x.IsActive}")
            .ToList();
        return ("code,name,customerCode,phone,isActive", rows);
    }

    private async Task<(string, IReadOnlyList<string>)> ExportStoreVendorBranches(CancellationToken cancellationToken)
    {
        var rows = (await repository.GetStoreVendorBranchesForExportAsync(cancellationToken))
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
