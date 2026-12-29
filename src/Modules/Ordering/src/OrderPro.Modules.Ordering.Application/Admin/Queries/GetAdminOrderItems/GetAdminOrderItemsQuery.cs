namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrderItems;

public sealed record GetAdminOrderItemsQuery(Guid? OrderId, string SearchTerm = "")
    : IQuery<IReadOnlyList<AdminOrderItemResponse>>;
