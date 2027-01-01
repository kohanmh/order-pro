namespace OrderPro.BuildingBlocks.Infrastructure.Data;

/// <summary>Retains an explicitly required concrete scoped registration for a command adapter.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class RegisterCommandRepositoryAsSelfAttribute : Attribute;