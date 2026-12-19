namespace OrderPro.BuildingBlocks.Infrastructure.Data;

/// <summary>Safe diagnostic metadata. A transient classification does not authorize replay.</summary>
public sealed record PersistenceFailureInfo(
    PersistenceFailure Kind,
    int? ProviderErrorNumber,
    string ExceptionType)
{
    public bool IsTransient => Kind is PersistenceFailure.Timeout or PersistenceFailure.Transient;
}
