using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Infrastructure.Database;
using OrderPro.BuildingBlocks.Infrastructure.Data;

namespace OrderPro.Modules.Pricing.Infrastructure.Vendors;

internal sealed class VendorRepository(CommandRepositoryContext<PricingDbContext> context) : GenericCommandRepository<Vendor, Guid, PricingDbContext>(context), IVendorCommandRepository
{



    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id && x.IsActive, cancellationToken);

    public Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.Code == code && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(Vendor vendor, byte[] rowVersion) =>
        SetOriginalValue(vendor, x => x.RowVersion, rowVersion);
}
