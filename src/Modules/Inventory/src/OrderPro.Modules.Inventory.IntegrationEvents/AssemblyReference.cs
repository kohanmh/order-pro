using System.Reflection;

namespace OrderPro.Modules.Inventory.IntegrationEvents;

public static class AssemblyReference
{
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;
}
