using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.DataImport.Application.SyncCheckpoints.Commands.UpdateSyncCheckpoint;

public sealed record UpdateSyncCheckpointCommand(
    long Id,
    string CheckpointJson,
    DateTime SuccessfulSyncAt) : ICommand;
