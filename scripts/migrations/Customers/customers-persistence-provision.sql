:ON ERROR EXIT
-- DBA step before granting Customers migration and runtime roles.
USE [$(CustomersDatabase)];
GO
SET XACT_ABORT ON;
DECLARE @mode nvarchar(32)=N'$(CustomersProvisioningMode)';
DECLARE @identity uniqueidentifier=TRY_CONVERT(uniqueidentifier, N'$(CustomersLogicalDatabaseId)');
IF DB_ID() <= 4 OR @mode NOT IN (N'Fresh', N'Existing')
    THROW 51100, 'Select a user database and the Fresh or Existing Customers provisioning mode.', 1;
IF @identity IS NULL OR @identity='00000000-0000-0000-0000-000000000000'
    THROW 51105, 'Provide the deployment GUID for this logical Customers database.', 1;

BEGIN TRANSACTION;
DECLARE @lock int;
EXEC @lock=sys.sp_getapplock @Resource=N'OrderPro.Customers.PermissionDeployment', @LockMode=N'Exclusive',
    @LockOwner=N'Transaction', @LockTimeout=10000;
IF @lock < 0 THROW 51101, 'Could not lock Customers provisioning.', 1;

IF @mode=N'Existing' AND OBJECT_ID(N'customers.__EFMigrationsHistory', N'U') IS NULL
    THROW 51102, 'Existing Customers databases require their original migration history.', 1;

IF @mode=N'Fresh' AND (
       EXISTS (SELECT 1 FROM sys.objects WHERE schema_id=SCHEMA_ID(N'customers')
               AND (OBJECT_ID(N'customers.__EFMigrationsHistory', N'U') IS NULL
                    OR (object_id<>OBJECT_ID(N'customers.__EFMigrationsHistory', N'U')
                        AND parent_object_id<>OBJECT_ID(N'customers.__EFMigrationsHistory', N'U'))))
       OR EXISTS (SELECT 1 FROM sys.objects WHERE schema_id=SCHEMA_ID(N'customers_messaging_archive')))
    THROW 51103, 'Fresh provisioning requires empty Customers and archive schemas.', 1;
IF @mode=N'Fresh' AND OBJECT_ID(N'customers.__EFMigrationsHistory', N'U') IS NOT NULL
    EXEC sys.sp_executesql N'IF EXISTS (SELECT 1 FROM customers.__EFMigrationsHistory)
        THROW 51103, ''Fresh provisioning requires empty Customers migration history.'', 1;';

IF DATABASE_PRINCIPAL_ID(N'orderpro_customers_schema_owner') IS NULL
    CREATE USER [orderpro_customers_schema_owner] WITHOUT LOGIN;

DECLARE @owner int=DATABASE_PRINCIPAL_ID(N'orderpro_customers_schema_owner');
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE principal_id=@owner AND type='S' AND authentication_type=0)
    OR EXISTS (SELECT 1 FROM sys.schemas WHERE name<>N'customers' AND principal_id=@owner)
    OR EXISTS (SELECT 1 FROM sys.schemas WHERE name=N'customers' AND principal_id<>@owner)
    THROW 51104, 'Review and set the dedicated Customers schema owner before provisioning.', 1;

-- CREATE USER can grant CONNECT even to the dedicated loginless owner.
IF EXISTS (SELECT 1 FROM sys.database_permissions WHERE grantee_principal_id=@owner
           AND class=0 AND permission_name=N'CONNECT' AND state='G')
    REVOKE CONNECT FROM [orderpro_customers_schema_owner];

IF SCHEMA_ID(N'customers') IS NULL
    EXEC(N'CREATE SCHEMA [customers] AUTHORIZATION [orderpro_customers_schema_owner]');
IF SCHEMA_ID(N'customers_messaging_archive') IS NULL
    EXEC(N'CREATE SCHEMA [customers_messaging_archive] AUTHORIZATION [dbo]');

IF @mode=N'Fresh' AND OBJECT_ID(N'customers.__EFMigrationsHistory', N'U') IS NULL
    EXEC(N'CREATE TABLE [customers].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    )');

IF NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=3 AND major_id=SCHEMA_ID(N'customers')
               AND minor_id=0 AND name=N'OrderPro.Customers.LogicalDatabaseId')
    EXEC sys.sp_addextendedproperty @name=N'OrderPro.Customers.LogicalDatabaseId', @value=@identity,
        @level0type=N'SCHEMA', @level0name=N'customers';
ELSE IF NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=3 AND major_id=SCHEMA_ID(N'customers')
                    AND minor_id=0 AND name=N'OrderPro.Customers.LogicalDatabaseId'
                    AND TRY_CONVERT(uniqueidentifier,value)=@identity)
    THROW 51106, 'Customers logical database identity differs from the deployment GUID.', 1;
COMMIT;
