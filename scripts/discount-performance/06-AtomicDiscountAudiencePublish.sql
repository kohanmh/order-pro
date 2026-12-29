-- DBA guidance for audience publication outside the application.
-- Application updates now insert replacement customers before deleting extras
-- and invalidate the audience cache only after the update transaction commits.
-- External SQL jobs must follow the same order.
--
-- Unsafe pattern:
--   1. Activate discount
--   2. Delete DiscountCustomers
--   3. Insert DiscountCustomers
-- Between steps 2 and 3 a restricted discount can be evaluated as public.
--
-- Safe pattern:
--   BEGIN TRANSACTION
--     Insert missing DiscountCustomers for the intended audience
--     Delete DiscountCustomers that are no longer intended
--     Activate the discount only after audience rows exist when the discount is restricted
--   COMMIT
--
-- Rollback: restore the previous DiscountCustomers set from the pre-change snapshot
-- and keep the discount inactive until the audience is complete.
--
-- This script does not mutate data.

SET NOCOUNT ON;

SELECT
    d.Id,
    d.Code,
    d.IsActive,
    AudienceRows = COUNT(dc.Id)
FROM [engagement].Discounts AS d
LEFT JOIN [engagement].DiscountCustomers AS dc ON dc.DiscountId = d.Id
GROUP BY d.Id, d.Code, d.IsActive
ORDER BY d.IsActive DESC, AudienceRows DESC, d.Code;
