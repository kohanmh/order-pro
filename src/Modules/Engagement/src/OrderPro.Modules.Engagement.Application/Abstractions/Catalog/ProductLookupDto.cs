namespace OrderPro.Modules.Engagement.Application.Abstractions.Catalog;

public sealed record ProductLookupDto(Guid Id, string Name, string Sku = "", string Barcode = "");
