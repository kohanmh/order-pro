using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Notification.Application.Abstractions.Data;

namespace OrderPro.Modules.Notification.Infrastructure.Database;

internal sealed class NotificationUnitOfWork(NotificationDbContext context)
    : EfUnitOfWork<NotificationDbContext>(context), IUnitOfWork
{
    public async Task<Result> SaveAsync(Error conflictError, CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (CommandWriteException)
        {
            return Result.Failure(conflictError);
        }
        catch (DbUpdateException)
        {
            return Result.Failure(conflictError);
        }
    }
}