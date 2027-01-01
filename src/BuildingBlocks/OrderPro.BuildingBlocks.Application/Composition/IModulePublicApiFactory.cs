namespace OrderPro.BuildingBlocks.Application.Composition;

/// <summary>Preserves explicit provider-owned construction for a scoped PublicApi contract.</summary>
public interface IModulePublicApiFactory<out TContract> where TContract : class
{
    static abstract TContract Create(IServiceProvider provider);
}
