using System.Reflection;

namespace OrderPro.Modules.DataImport.Application;

public static class AssemblyReference
{
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;
}
