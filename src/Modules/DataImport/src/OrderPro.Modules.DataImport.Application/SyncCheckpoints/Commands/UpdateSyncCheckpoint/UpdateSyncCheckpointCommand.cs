using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;

namespace OrderPro.Modules.DataImport.Application.SyncCheckpoints.Commands.UpdateSyncCheckpoint;

public sealed record UpdateSyncCheckpointCommand(
    long Id,
    string? LastProcessedId,
    int LastProcessedPage,
    long ExtractedRecords,
    SyncCheckpointStatus Status) : ICommand;
