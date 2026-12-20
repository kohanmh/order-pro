using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Customers.Application.Export.Queries.ExportCustomersMasterData;

namespace OrderPro.Modules.Customers.Application.Export.Queries;

internal interface IExportQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<CountryExportRow>> GetCountriesForExportAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<ProvinceExportRow>> GetProvincesForExportAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<CityExportRow>> GetCitiesForExportAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerCategoryExportRow>> GetCustomerCategoriesForExportAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<StoreCategoryExportRow>> GetStoreCategoriesForExportAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerExportRow>> GetCustomersForExportAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<StoreExportRow>> GetStoresForExportAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<StoreVendorBranchExportRow>> GetStoreVendorBranchesForExportAsync(CancellationToken cancellationToken);
}
