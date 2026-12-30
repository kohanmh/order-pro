namespace OrderPro.Modules.Customers.PublicApi;

public sealed record DiscountScope(Guid Id, Guid[] Vendors, Guid[] Customers, Guid[] Groups, Guid[] StoreGroups)
{
    public bool IsPublic => Customers.Length + Groups.Length + StoreGroups.Length == 0;
}

public sealed record AudienceMember(Guid Id, string Code, string Name);

public interface IDiscountAudienceDirectory
{
    Task<IReadOnlyDictionary<Guid, int>> CountAsync(
        IReadOnlyCollection<DiscountScope> scopes, string? exactCode, CancellationToken cancellationToken);

    Task<IReadOnlyList<AudienceMember>> SearchAsync(
        DiscountScope scope, string? exactCode, string search, int offset, int limit, CancellationToken cancellationToken);
}
