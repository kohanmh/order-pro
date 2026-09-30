using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCarts;

internal sealed class GetAdminCartsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users,
    ICustomerDirectoryClient directory)
    : IQueryHandler<GetAdminCartsQuery, IReadOnlyList<AdminCartResponse>>
{
    public async Task<Result<IReadOnlyList<AdminCartResponse>>> Handle(
        GetAdminCartsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (250)
                c.Id,
                c.UserId,
                c.CustomerId,
                c.StoreId,
                c.CreatedAtUtc
            FROM [ordering].Carts AS c
            WHERE (@CustomerId IS NULL OR c.CustomerId = @CustomerId)
            ORDER BY c.UpdatedAtUtc DESC, c.Id DESC;
            """;

        List<CartListRow> rows = (await connection.QueryAsync<CartListRow>(
            sql,
            new { request.CustomerId })).AsList();
        if (rows.Count == 0)
        {
            return Array.Empty<AdminCartResponse>();
        }

        Guid[] userIds = rows.Select(row => row.UserId).Where(id => id != Guid.Empty).Distinct().ToArray();
        Guid[] customerIds = rows.Select(row => row.CustomerId).Where(id => id != Guid.Empty).Distinct().ToArray();
        Guid[] storeIds = rows
            .Where(row => row.StoreId is Guid storeId && storeId != Guid.Empty)
            .Select(row => row.StoreId!.Value)
            .Distinct()
            .ToArray();

        IReadOnlyDictionary<Guid, UserDirectoryItem> userMap =
            await users.GetByIdsAsync(userIds, request.AccessToken, cancellationToken);
        IReadOnlyDictionary<Guid, string> customerMap =
            await directory.GetCustomerNamesAsync(customerIds, request.AccessToken, cancellationToken);
        IReadOnlyDictionary<Guid, string> storeMap =
            await directory.GetStoreNamesAsync(storeIds, request.AccessToken, cancellationToken);

        return rows.Select(row =>
        {
            userMap.TryGetValue(row.UserId, out UserDirectoryItem? user);
            string fullname = user is null
                ? string.Empty
                : $"{user.FirstName} {user.LastName}".Trim();
            customerMap.TryGetValue(row.CustomerId, out string? customerName);
            string storeName = row.StoreId is Guid storeId && storeMap.TryGetValue(storeId, out string? name)
                ? name
                : string.Empty;
            return new AdminCartResponse(
                row.Id,
                new AdminCartUserResponse(row.UserId, fullname, user?.Mobile ?? string.Empty),
                customerName ?? string.Empty,
                storeName,
                row.CreatedAtUtc);
        }).ToArray();
    }

    private sealed record CartListRow(
        Guid Id,
        Guid UserId,
        Guid CustomerId,
        Guid? StoreId,
        DateTime CreatedAtUtc);
}
