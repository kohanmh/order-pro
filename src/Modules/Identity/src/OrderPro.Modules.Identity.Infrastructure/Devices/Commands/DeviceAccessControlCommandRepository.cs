using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Devices;

internal sealed class DeviceAccessControlCommandRepository(CommandRepositoryContext<IdentityDbContext> session) : GenericCommandRepository<DeviceAccessControl, Guid, IdentityDbContext>(session), IDeviceAccessControlCommandRepository
{
    public override Task<DeviceAccessControl?> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<DeviceAccessControl>(control => control.Id == userId, cancellationToken);

}
