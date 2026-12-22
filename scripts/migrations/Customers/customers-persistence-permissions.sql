:ON ERROR EXIT
-- Uses dedicated pilot identities pre-provisioned by the DBA. Do not pass the shared runtime identities.
USE [$(CustomersDatabase)];
GO
SET XACT_ABORT ON;
DECLARE @deployment uniqueidentifier=TRY_CONVERT(uniqueidentifier, N'$(CustomersPermissionDeployment)');
IF @deployment IS NULL OR DB_ID() <= 4 OR SCHEMA_ID(N'customers') IS NULL
    THROW 51080, 'Expected a deployment GUID and the Customers schema in a user database.', 1;
IF OBJECT_ID(N'customers.__EFMigrationsHistory', N'U') IS NULL
    THROW 51081, 'Provision the Customers migration history before applying runtime roles.', 1;

BEGIN TRANSACTION;
DECLARE @lock int;
EXEC @lock=sys.sp_getapplock @Resource=N'OrderPro.Customers.PermissionDeployment', @LockMode=N'Exclusive',
    @LockOwner=N'Transaction', @LockTimeout=10000;
IF @lock < 0 THROW 51082, 'Could not lock the Customers permission deployment.', 1;

DECLARE @existing nvarchar(1024);
SELECT @existing=CONVERT(nvarchar(1024),value)
FROM sys.extended_properties WHERE class=0 AND name=N'OrderPro.Customers.PermissionDeployment';
IF @existing IS NOT NULL AND LEFT(@existing,37) <> CONVERT(nvarchar(36),@deployment)+N'|'
    THROW 51083, 'A different Customers permission deployment already owns the roles.', 1;
IF @existing IS NOT NULL
BEGIN
    COMMIT;
    RETURN;
END;
IF DATABASE_PRINCIPAL_ID(N'orderpro_customers_query_role') IS NOT NULL
    OR DATABASE_PRINCIPAL_ID(N'orderpro_customers_command_role') IS NOT NULL
    OR DATABASE_PRINCIPAL_ID(N'orderpro_customers_migration_role') IS NOT NULL
    THROW 51084, 'A reserved role already exists. Existing roles and grants will not be modified.', 1;

IF EXISTS (
    SELECT 1
    FROM (VALUES (N'orderpro_customers_query'),(N'orderpro_customers_command'),(N'orderpro_customers_migration')) names(name)
    LEFT JOIN sys.database_principals AS u ON u.name=names.name
    LEFT JOIN sys.server_principals AS l ON l.name=names.name AND l.sid=u.sid
    WHERE l.principal_id IS NULL OR l.is_disabled=1
)
    THROW 51085, 'Provision the three distinct enabled logins and matching database users first.', 1;

CREATE ROLE [orderpro_customers_query_role] AUTHORIZATION [dbo];
CREATE ROLE [orderpro_customers_command_role] AUTHORIZATION [dbo];
CREATE ROLE [orderpro_customers_migration_role] AUTHORIZATION [dbo];
ALTER ROLE [orderpro_customers_query_role] ADD MEMBER [orderpro_customers_query];
ALTER ROLE [orderpro_customers_command_role] ADD MEMBER [orderpro_customers_command];
ALTER ROLE [orderpro_customers_migration_role] ADD MEMBER [orderpro_customers_migration];
GRANT SELECT ON SCHEMA::[customers] TO [orderpro_customers_query_role];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[customers] TO [orderpro_customers_command_role];
DENY INSERT, UPDATE, DELETE ON OBJECT::[customers].[__EFMigrationsHistory] TO [orderpro_customers_command_role];
GRANT SELECT, INSERT, UPDATE, DELETE, ALTER, REFERENCES, VIEW DEFINITION ON SCHEMA::[customers] TO [orderpro_customers_migration_role];
GRANT CREATE TABLE TO [orderpro_customers_migration_role];

DECLARE @marker nvarchar(1024);
SELECT @marker=CONVERT(nvarchar(36),@deployment)+N'|'+STRING_AGG(
    CONCAT(name,N':',principal_id,N':',CONVERT(varchar(172),sid,2),N':',CONVERT(varchar(23),create_date,121)),N'|')
    WITHIN GROUP (ORDER BY name)
FROM sys.database_principals WHERE name IN (
    N'orderpro_customers_query_role',N'orderpro_customers_command_role',N'orderpro_customers_migration_role');
EXEC sys.sp_addextendedproperty @name=N'OrderPro.Customers.PermissionDeployment', @value=@marker;
COMMIT;
