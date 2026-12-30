namespace OrderPro.Modules.Inventory.Application.Abstractions.Identity;

internal interface IInventoryCaller
{
    Task<bool> IsAuthorizedAsync(string permission);
}
