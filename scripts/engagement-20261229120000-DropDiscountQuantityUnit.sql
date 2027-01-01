-- Engagement: drop obsolete Discounts.QuantityUnit header column.
-- MigrationId: 20261229120000_DropDiscountQuantityUnit
-- ProductVersion: 10.0.11
--
-- Volume condition basis lives on DiscountTiers.CalculationBasis.
-- This script does not DELETE or TRUNCATE discount, order, or financial rows.
-- Existing indexes are not created, dropped, or altered.
-- If QuantityUnit participates in an index, the script stops.
--
-- Idempotent: skips the column drop and the history row when already applied.
-- Deploy the new Backend before running this script.
-- Run against the target database yourself. This file does not choose the server.
-- Stage and Production are out of scope unless an operator runs it explicitly.
--
-- Down is not in this file. EF Down re-adds nvarchar(10) NOT NULL DEFAULT N'Piece'.
-- Previous header values cannot be restored after the drop.

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'[engagement].[Discounts]', N'U') IS NULL
BEGIN
    THROW 50001, N'engagement.Discounts was not found.', 1;
END

IF EXISTS (
    SELECT 1
    FROM sys.index_columns AS ic
    INNER JOIN sys.columns AS c
        ON c.object_id = ic.object_id
       AND c.column_id = ic.column_id
    WHERE ic.object_id = OBJECT_ID(N'[engagement].[Discounts]')
      AND c.name = N'QuantityUnit')
BEGIN
    THROW 50002, N'QuantityUnit is part of an existing index; aborting so indexes stay unchanged.', 1;
END

BEGIN TRANSACTION;

IF COL_LENGTH(N'engagement.Discounts', N'QuantityUnit') IS NOT NULL
BEGIN
    DECLARE @dropSql nvarchar(max) = N'';

    SELECT @dropSql = @dropSql + N'ALTER TABLE [engagement].[Discounts] DROP CONSTRAINT [' + dc.name + N'];'
    FROM sys.default_constraints AS dc
    INNER JOIN sys.columns AS c
        ON c.object_id = dc.parent_object_id
       AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID(N'[engagement].[Discounts]')
      AND c.name = N'QuantityUnit';

    SELECT @dropSql = @dropSql + N'ALTER TABLE [engagement].[Discounts] DROP CONSTRAINT [' + cc.name + N'];'
    FROM sys.check_constraints AS cc
    WHERE cc.parent_object_id = OBJECT_ID(N'[engagement].[Discounts]')
      AND cc.definition LIKE N'%QuantityUnit%';

    IF @dropSql <> N''
    BEGIN
        EXEC sys.sp_executesql @dropSql;
    END

    ALTER TABLE [engagement].[Discounts]
        DROP COLUMN [QuantityUnit];
END

IF NOT EXISTS (
    SELECT 1
    FROM [engagement].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229120000_DropDiscountQuantityUnit')
BEGIN
    INSERT INTO [engagement].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261229120000_DropDiscountQuantityUnit', N'10.0.11');
END

COMMIT TRANSACTION;
