using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Roles;
namespace OrderPro.Modules.Identity.Domain.Permissions;

public sealed class Permission : Entity<int>
{
    public Permission() { }
    public string Name { get; private set; }
    public string DisplayNameFa { get; private set; }
    public ApplicationType Application { get; private set; }
    public string Module { get; private set; }
    public string ModuleFa { get; private set; }
    public string Resource { get; private set; }
    public string ResourceFa { get; private set; }
}
