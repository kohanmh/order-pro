using OrderPro.Modules.Customers.Domain.Stores;
namespace OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;

public sealed class StoreMethodRestriction
{
    private StoreMethodRestriction() { }
    private StoreMethodRestriction(Guid id, StoreMethodScope scope, Guid scopeId, StoreMethodKind kind, Guid methodId)
    {
        Id = id;
        Scope = scope;
        ScopeId = scopeId;
        Kind = kind;
        MethodId = methodId;
    }
    public Guid Id { get; private set; }
    public StoreMethodScope Scope { get; private set; }
    public Guid ScopeId { get; private set; }
    public StoreMethodKind Kind { get; private set; }
    public Guid MethodId { get; private set; }

    public static StoreMethodRestriction Create(StoreMethodScope scope, Guid scopeId, StoreMethodKind kind, Guid methodId)
    {
        return new StoreMethodRestriction(Guid.NewGuid(), scope, scopeId, kind, methodId);
    }
}