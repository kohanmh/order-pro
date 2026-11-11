using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.DataImport.Application.SyncCheckpoints.Commands.CreateSyncCheckpoint;

public sealed record CreateSyncCheckpointCommand(
    string SourceCode,
    string EntityType,
    string PublicationBatchId,
    int BatchSize,
    long? TotalRecords = null) : ICommand<long>;
