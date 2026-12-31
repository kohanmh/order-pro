namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.SearchVisitors;

internal sealed record VisitorRow(Guid Id, Guid UserId, string Code, DateTime CreatedAtUtc);
