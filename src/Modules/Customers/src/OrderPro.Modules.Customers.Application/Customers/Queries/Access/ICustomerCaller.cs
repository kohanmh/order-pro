namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal interface ICustomerCaller
{
    Guid? Subject { get; }
    bool HasPermission(string permission);
}
