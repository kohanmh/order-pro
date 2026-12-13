namespace OrderPro.Modules.Inventory.Domain.Warehouses;

public static class WarehouseErrors
{
    public static Error NotFound(Guid warehouseId) =>
        Error.NotFound("Warehouses.NotFound", $"انبار با شناسه {warehouseId} یافت نشد.");

    public static readonly Error InvalidText =
        Error.Problem("Warehouses.InvalidText", "متن مربوط به انبار نامعتبر است.");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Warehouses.CodeAlreadyExists", "کد انبار از قبل وجود دارد.");

    public static readonly Error Inactive =
        Error.Problem("Warehouses.Inactive", "انبار غیرفعال است.");

    public static readonly Error InvalidCursor =
        Error.Problem("Warehouses.InvalidCursor", "مقدار نشانگر (Cursor) نامعتبر است.");

    public static readonly Error BranchOwnershipLocked =
        Error.Problem("Warehouses.BranchOwnershipLocked", "شعبه تامین کننده انبار پس از ثبت موجودی قابل تغییر نیست.");
}
