namespace OrderPro.BuildingBlocks.Application.Data;

public enum TransactionIsolation
{
    ReadCommitted,
    RepeatableRead,
    Serializable,
    Snapshot
}
