using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;

namespace OrderPro.Modules.FieldSales.Infrastructure.Database;

internal sealed class FieldSalesUnitOfWork(FieldSalesDbContext context) : EfUnitOfWork<FieldSalesDbContext>(context), IUnitOfWork
{
    public async Task<Result> SaveAsync(
        Error concurrencyError,
        Error conflictError,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (CommandWriteException exception) when (exception.IsConcurrency)
        {
            return Result.Failure(concurrencyError);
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
