namespace OrderPro.BuildingBlocks.Infrastructure.Data;

public enum PersistenceFailure
{
    NotApplicable,
    Cancellation,
    Concurrency,
    UniqueConstraint,
    Constraint,
    Timeout,
    Transient,
    Unexpected
}
