using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;

internal static class CustomerWriteErrors
{
    internal static readonly (string Table, string Name) RegistrationCustomerId = ("customers.Customers", "PK_Customers");
    internal static readonly (string Table, string Name) RegistrationStoreId = ("customers.Stores", "PK_Stores");
    internal static readonly (string Table, string Name) StoreVendorBranch =
        ("customers.StoreVendorBranches", "IX_StoreVendorBranches_StoreId_VendorId");

    internal static Task<Result> SaveWithConcurrencyAsync(
        this ICustomersUnitOfWork unitOfWork,
        Error concurrencyError,
        (string Table, string Name)? expectedDuplicate = null,
        Error? duplicateError = null,
        CancellationToken cancellationToken = default) =>
        MapAsync(async token =>
        {
            await unitOfWork.SaveChangesAsync(token);
            return Result.Success();
        }, concurrencyError, expectedDuplicate, duplicateError, cancellationToken);

    internal static async Task<Result> MapAsync(
        Func<CancellationToken, Task<Result>> operation,
        Error concurrencyError,
        (string Table, string Name)? expectedDuplicate = null,
        Error? duplicateError = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await operation(cancellationToken);
        }
        catch (CommandWriteException exception) when (exception.IsConcurrency)
        {
            return Result.Failure(concurrencyError);
        }
        catch (CommandWriteException exception) when (duplicateError is not null
            && expectedDuplicate is { } expected
            && (exception.TableName, exception.ConstraintName) == expected)
        {
            return Result.Failure(duplicateError);
        }
    }
}
