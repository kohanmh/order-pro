namespace OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

internal sealed record EtlPublicationBatch(
    long Id,
    string TableName,
    Guid Guid,
    DateTime StartDate,
    int Status);
