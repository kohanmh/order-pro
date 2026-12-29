BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229123527_UnifyCatalogBusinessIdempotency'
)
BEGIN
    -- The previous table did not have a unique index on Key. Stop if its records
    -- cannot be transferred into the shared table without discarding a receipt.
    IF EXISTS (
        SELECT [Key] FROM catalog.MutationReceipts WITH (TABLOCKX, HOLDLOCK)
        GROUP BY [Key] HAVING COUNT_BIG(*) > 1
    )
        THROW 51204, 'Reconcile duplicate Catalog mutation receipt keys before cutover.', 1;

    IF EXISTS (
        SELECT 1 FROM catalog.MutationReceipts
        WHERE LEN(Fingerprint) <> 64
            OR Fingerprint COLLATE Latin1_General_100_BIN2 LIKE N'%[^0-9a-f]%'
    )
        THROW 51205, 'Reconcile Catalog mutation receipts whose fingerprints cannot be transferred.', 1;

    INSERT INTO catalog.IdempotencyRecords
        (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResourceId,
         Result, ResultVersion, CreatedAtUtc, CompletedAtUtc, ExpiresAtUtc)
    SELECT Id, N'catalog-mutation', N'global', [Key], Fingerprint, ResourceId,
           NULL, 1, CreatedAtUtc, CreatedAtUtc, NULL
    FROM catalog.MutationReceipts;

    IF SCHEMA_ID(N'catalog_messaging_archive') IS NULL
        EXEC(N'CREATE SCHEMA [catalog_messaging_archive]');
    ALTER SCHEMA catalog_messaging_archive TRANSFER catalog.MutationReceipts;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229123527_UnifyCatalogBusinessIdempotency'
)
BEGIN
    INSERT INTO [catalog].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261229123527_UnifyCatalogBusinessIdempotency', N'10.0.11');
END;

COMMIT;
GO
