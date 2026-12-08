namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrder;

public sealed record GetAdminOrderQuery(
    Guid OrderId,
    string AccessToken) : IQuery<AdminOrderDetailResponse>;
