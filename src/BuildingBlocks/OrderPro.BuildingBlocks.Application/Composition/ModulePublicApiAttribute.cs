namespace OrderPro.BuildingBlocks.Application.Composition;

/// <summary>Opts a provider implementation into one exact scoped PublicApi registration.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class ModulePublicApiAttribute(Type contract, Type? aliasOf = null) : Attribute
{
    public Type Contract { get; } = contract;
    public Type? AliasOf { get; } = aliasOf;
}
