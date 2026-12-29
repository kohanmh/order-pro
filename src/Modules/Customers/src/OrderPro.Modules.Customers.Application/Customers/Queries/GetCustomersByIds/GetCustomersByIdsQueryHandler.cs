using OrderPro.Modules.Customers.Application.Customers.Queries.Access;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomersByIds;

internal sealed class GetCustomersByIdsQueryHandler(ICustomerQueryRepository repository, ICustomerSearchScope authorization)
    : IQueryHandler<GetCustomersByIdsQuery, IReadOnlyList<CustomerNameResponse>>
{
    public async Task<Result<IReadOnlyList<CustomerNameResponse>>> Handle(
        GetCustomersByIdsQuery request,
        CancellationToken cancellationToken)
    {
        Result<CustomerSearchScope?> access = await authorization.ResolveLookupAsync(request.CallerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CustomerNameResponse>>(access.Error);
        }

        Guid[] ids = request.Ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<CustomerNameResponse>();
        }

        IReadOnlyList<CustomerNameResponse> rows = await repository.GetCustomersByIdsAsync(ids, cancellationToken, access.Value);
        return Result.Success(rows);
    }
}
