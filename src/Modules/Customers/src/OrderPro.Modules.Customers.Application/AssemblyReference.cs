using System.Reflection;

namespace OrderPro.Modules.Customers.Application;

public static class AssemblyReference
{
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;
}
