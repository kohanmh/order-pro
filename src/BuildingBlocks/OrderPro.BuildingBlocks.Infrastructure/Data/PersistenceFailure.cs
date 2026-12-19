namespace OrderPro.BuildingBlocks.Infrastructure.Data;

public enum PersistenceFailure
{
    None,
    NotApplicable,
    Cancellation,
    Concurrency,
    UniqueConstraint,
    Constraint,
    Timeout,
    Transient,
    Unexpected
}
