namespace OrderPro.Modules.Customers.Application.Export.Queries.ExportCustomersMasterData;

internal sealed record CustomerExportRow(string Code, string Name, string? Phone, string? NationalCode, string? EconomicCode, decimal CreditLimit, bool IsActive);
