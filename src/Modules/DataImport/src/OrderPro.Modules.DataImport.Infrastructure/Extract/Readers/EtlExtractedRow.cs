namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Readers;

internal sealed record EtlExtractedRow(string ExternalId, string? SourceVersion, string Payload);
