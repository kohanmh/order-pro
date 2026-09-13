using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public sealed class SalesRoute : Entity
{
    private SalesRoute() { }
    private SalesRoute(Guid id, string name, string code, DateTime now)
    {

        Id = id;
        Name = name;
        Code = code;
        CreatedAtUtc = now;
    }
    public Guid Id { get; private set; }
    public string Name { get; private set; }
    public string Code { get; private set; }
    public bool IsActive { get; private set; }
    public Guid? CityId { get; private set; }
    public Guid? SalesLineId { get; private set; }
    public Guid? VerificationPolicyId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static SalesRoute Create(Guid id, string name, string code, DateTime now) =>
        new(id, name, code, now);

    public void AssignVerificationPolicy(Guid? policyId)
    {
        VerificationPolicyId = policyId;
    }

    public void Archive() => IsActive = false;
}