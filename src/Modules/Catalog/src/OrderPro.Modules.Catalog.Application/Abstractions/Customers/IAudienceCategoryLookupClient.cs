namespace OrderPro.Modules.Catalog.Application.Abstractions.Customers;

public sealed record AudienceCategoryLookupItem(Guid Id, string Name);

public interface IAudienceCategoryLookupClient
{
    Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);
}
