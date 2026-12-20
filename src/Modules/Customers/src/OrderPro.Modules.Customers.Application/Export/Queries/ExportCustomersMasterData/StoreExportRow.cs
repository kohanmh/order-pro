namespace OrderPro.Modules.Customers.Application.Export.Queries.ExportCustomersMasterData;

internal sealed record StoreExportRow(string Code, string Name, string CustomerCode, string? Phone, bool IsActive);
