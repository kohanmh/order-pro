namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal sealed record CustomerAccessState(bool IsActive, bool IsDeleted, bool IsMember, bool HasStoreGrants);
