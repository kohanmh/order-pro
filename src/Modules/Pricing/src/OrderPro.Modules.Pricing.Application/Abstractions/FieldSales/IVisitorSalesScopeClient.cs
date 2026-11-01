using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.Application.Abstractions.FieldSales;

public sealed record VisitorSalesScope(
    bool Restricted,
    Guid? SalesLineId,
    Guid? VendorBranchId,
    IReadOnlySet<Guid> ProductIds);

public interface IVisitorSalesScopeClient
{
    Task<Result<VisitorSalesScope>> GetAsync(CancellationToken cancellationToken = default);
}
