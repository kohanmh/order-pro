namespace OrderPro.BuildingBlocks.Application.Data;

/// <summary>Exposes a provider-independent concurrency conflict or an identified unique constraint.</summary>
public sealed class CommandWriteException(
    Exception innerException,
    string? constraintName = null,
    string? tableName = null) : Exception("The command write failed.", innerException)
{
    public bool IsConcurrency => ConstraintName is null;
    public string? ConstraintName { get; } = constraintName;
    public string? TableName { get; } = tableName;
}
