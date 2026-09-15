using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRates;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRate;

public sealed record GetAdminTaxRateQuery(Guid Id) : IQuery<TaxRateAdminResponse>;
