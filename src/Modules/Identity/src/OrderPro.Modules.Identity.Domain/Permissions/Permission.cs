using OrderPro.Modules.Identity.Domain.Roles;

namespace OrderPro.Modules.Identity.Domain.Permissions;

public sealed class Permission
{
    public Permission() { }
    public int Id { get; set; }
    public string Name { get; set; }
    public ApplicationType Application { get; set; }
    public string Module { get; set; }
    public string Resource { get; set; }
}
