BEGIN TRANSACTION;
CREATE TABLE [fieldsales].[VisitActivities] (
    [Id] uniqueidentifier NOT NULL,
    [VisitId] uniqueidentifier NOT NULL,
    [ActorUserId] uniqueidentifier NOT NULL,
    [Action] nvarchar(40) NOT NULL,
    [MetadataJson] nvarchar(4000) NOT NULL,
    [OccurredAtUtc] datetime2 NOT NULL,
    CONSTRAINT [PK_VisitActivities] PRIMARY KEY ([Id])
);

CREATE INDEX [IX_VisitActivities_ActorUserId_OccurredAtUtc] ON [fieldsales].[VisitActivities] ([ActorUserId], [OccurredAtUtc]);

CREATE INDEX [IX_VisitActivities_VisitId_OccurredAtUtc_Id] ON [fieldsales].[VisitActivities] ([VisitId], [OccurredAtUtc], [Id]);

INSERT INTO [fieldsales].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261101084556_Add VisitActivities', N'10.0.11');

COMMIT;
GO

