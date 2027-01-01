using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Domain;

public enum TurnStatus
{
    Queued = 1,
    Running = 2,
    Completed = 3,
    Failed = 4
}
