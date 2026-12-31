using OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevices;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Identity.Application.AppClients;
using OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevice;
using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Application.Devices.Queries;

internal interface IDeviceAdminQueryRepository : IQueryRepository
{
    Task<DeviceAdminRow?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<DeviceAdminListRow> Items)> GetPageAsync(Guid? userId, string term, int page, int pageSize, CancellationToken cancellationToken);

    Task<int?> GetMaxActiveDevicesAsync(Guid userId, CancellationToken cancellationToken);
    Task<Guid?> GetAllowedDeviceAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<UserDeviceRow>> GetUserDevicesAsync(Guid userId, AppClient appClient, CancellationToken cancellationToken);
}

internal sealed record UserDeviceRow(Guid Id, Guid InstallationId, string? DeviceName, string Platform, bool IsActive, DateTime RegisteredAt, DateTime? LastSeenAt);
