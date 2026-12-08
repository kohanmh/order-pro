namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItemsByIds;

public sealed record GetAdminOrderItemsByIdsQuery(
    IReadOnlyList<Guid> Ids) : IQuery<IReadOnlyList<AdminOrderItemResponse>>;