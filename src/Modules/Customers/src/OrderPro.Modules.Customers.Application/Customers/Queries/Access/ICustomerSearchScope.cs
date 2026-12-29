namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal interface ICustomerSearchScope
{
    Task<Result<CustomerSearchScope>> ResolveAsync(Guid userId, CancellationToken cancellationToken);

    // The in-process directory facade owns its caller authorization. HTTP supplies its authenticated subject.
    async Task<Result<CustomerSearchScope?>> ResolveLookupAsync(Guid? callerId, CancellationToken cancellationToken)
    {
        if (callerId is not Guid userId)
        {
            return Result.Success<CustomerSearchScope?>(null);
        }

        Result<CustomerSearchScope> access = await ResolveAsync(userId, cancellationToken);
        return access.IsSuccess
            ? Result.Success<CustomerSearchScope?>(access.Value)
            : Result.Failure<CustomerSearchScope?>(access.Error);
    }

    async Task<Result> RequireDirectoryReadAsync(Guid? callerId, CancellationToken cancellationToken)
    {
        Result<CustomerSearchScope?> access = await ResolveLookupAsync(callerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure(access.Error);
        }

        return access.Value is { CanReadDirectory: false }
            ? Result.Failure(StoreOrderableAccess.Denied)
            : Result.Success();
    }
}
