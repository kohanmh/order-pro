using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Export.Queries.ExportCustomersMasterData;

public sealed record ExportCustomersMasterDataQuery(string Resource) : IQuery<CustomersExportResponse>;

public sealed record CustomersExportResponse(
    string Resource,
    string Format,
    string Content);
