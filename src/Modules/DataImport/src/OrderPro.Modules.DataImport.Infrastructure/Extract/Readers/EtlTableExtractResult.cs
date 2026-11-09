namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers;

internal sealed record EtlTableExtractResult(string EntityType, int RowCount);
