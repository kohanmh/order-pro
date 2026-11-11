namespace OrderPro.Modules.DataImport.Infrastructure.Extract;

internal sealed record EtlPublicationBatch(
    long Id,
    string TableName,
    Guid Guid,
    DateTime StartDate,
    int Status);
