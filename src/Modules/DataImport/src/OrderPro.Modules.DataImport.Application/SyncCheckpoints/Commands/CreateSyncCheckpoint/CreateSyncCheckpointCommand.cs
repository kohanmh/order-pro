using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.DataImport.Application.SyncCheckpoints.Commands.CreateSyncCheckpoint;

public sealed record CreateSyncCheckpointCommand(
    string SourceCode,
    string EntityType,
    string CheckpointJson) : ICommand<long>;

public sealed record Test(int Id);