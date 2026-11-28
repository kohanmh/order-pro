using OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Devices;

internal sealed class DeviceAccessControlRepository(IdentityDbContext context) : IDeviceAccessControlRepository
{
    public Task<DeviceAccessControl?> GetAsync(Guid userId, CancellationToken cancellationToken = default) =>
        context.DeviceAccessControls.FirstOrDefaultAsync(control => control.UserId == userId, cancellationToken);

    public void Insert(DeviceAccessControl control) => context.DeviceAccessControls.Add(control);
}
