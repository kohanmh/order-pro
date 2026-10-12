-- Engagement: Banner AudienceJson + PushCampaign media columns
-- MigrationId: 20261010103539_AddBannerAudienceAndPushCampaignMedia
-- Idempotent-ish: skips columns that already exist.

BEGIN TRANSACTION;

IF COL_LENGTH(N'engagement.PushCampaigns', N'LastError') IS NULL
BEGIN
    ALTER TABLE [engagement].[PushCampaigns]
    ADD [LastError] nvarchar(2000) NOT NULL CONSTRAINT [DF_PushCampaigns_LastError] DEFAULT (N'');
END

IF COL_LENGTH(N'engagement.PushCampaigns', N'MediaKind') IS NULL
BEGIN
    ALTER TABLE [engagement].[PushCampaigns]
    ADD [MediaKind] nvarchar(20) NOT NULL CONSTRAINT [DF_PushCampaigns_MediaKind] DEFAULT (N'');
END

IF COL_LENGTH(N'engagement.PushCampaigns', N'PosterObjectKey') IS NULL
BEGIN
    ALTER TABLE [engagement].[PushCampaigns]
    ADD [PosterObjectKey] nvarchar(500) NULL;
END

IF COL_LENGTH(N'engagement.Banners', N'AudienceJson') IS NULL
BEGIN
    ALTER TABLE [engagement].[Banners]
    ADD [AudienceJson] nvarchar(max) NOT NULL CONSTRAINT [DF_Banners_AudienceJson] DEFAULT (N'');
END

IF COL_LENGTH(N'engagement.Banners', N'UpdatedAtUtc') IS NULL
BEGIN
    ALTER TABLE [engagement].[Banners]
    ADD [UpdatedAtUtc] datetime2 NOT NULL CONSTRAINT [DF_Banners_UpdatedAtUtc] DEFAULT ('0001-01-01T00:00:00.0000000');
END

IF NOT EXISTS (
    SELECT 1
    FROM [engagement].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261010103539_AddBannerAudienceAndPushCampaignMedia')
BEGIN
    INSERT INTO [engagement].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261010103539_AddBannerAudienceAndPushCampaignMedia', N'10.0.11');
END

COMMIT TRANSACTION;
