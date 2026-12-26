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
IF SCHEMA_ID(N'customers_messaging_archive') IS NULL
    THROW 51091, 'Provision the Customers archive schema through the approved archive procedure first.', 1;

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
    IF RIGHT(@existing,3)<>N'|v2'
        THROW 51094, 'Roll back the previous Customers permission deployment before applying these roles.', 1;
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
    WHERE l.type IS NULL OR l.type <> 'S' OR u.type <> 'S' OR l.is_disabled=1
)
    THROW 51085, 'Provision the three distinct enabled SQL logins and matching database users first.', 1;

DECLARE @owner int=DATABASE_PRINCIPAL_ID(N'orderpro_customers_schema_owner');
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE principal_id=@owner AND type='S' AND authentication_type=0)
    OR EXISTS (SELECT 1 FROM sys.schemas WHERE name=N'customers' AND principal_id<>@owner)
    OR EXISTS (SELECT 1 FROM sys.schemas WHERE name<>N'customers' AND principal_id=@owner)
    OR EXISTS (SELECT 1 FROM sys.objects WHERE schema_id<>SCHEMA_ID(N'customers') AND principal_id=@owner)
    OR EXISTS (SELECT 1 FROM sys.objects WHERE schema_id=SCHEMA_ID(N'customers') AND principal_id<>@owner)
    OR EXISTS (SELECT 1 FROM sys.database_permissions WHERE grantee_principal_id=@owner AND state IN ('G','W'))
    OR EXISTS (SELECT 1 FROM sys.database_role_members WHERE member_principal_id=@owner)
    OR EXISTS (SELECT 1 FROM sys.databases WHERE database_id=DB_ID() AND (is_trustworthy_on=1 OR is_db_chaining_on=1))
    OR EXISTS (SELECT 1 FROM sys.configurations WHERE name=N'cross db ownership chaining' AND value_in_use=1)
    THROW 51092, 'Customers requires a dedicated loginless schema owner and disabled cross-database ownership chaining and TRUSTWORTHY.', 1;

DECLARE @users table (DatabaseId int, ServerId int, Sid varbinary(85));
INSERT @users
SELECT u.principal_id,l.principal_id,l.sid
FROM sys.database_principals AS u JOIN sys.server_principals AS l ON l.sid=u.sid AND l.name=u.name
WHERE u.name IN (N'orderpro_customers_query',N'orderpro_customers_command',N'orderpro_customers_migration');
IF EXISTS (SELECT 1 FROM sys.database_role_members WHERE member_principal_id IN (SELECT DatabaseId FROM @users))
    OR EXISTS (SELECT 1 FROM sys.server_role_members WHERE member_principal_id IN (SELECT ServerId FROM @users))
    OR EXISTS (SELECT 1 FROM sys.databases WHERE owner_sid IN (SELECT Sid FROM @users))
    OR EXISTS (SELECT 1 FROM sys.schemas WHERE principal_id IN (SELECT DatabaseId FROM @users))
    OR EXISTS (SELECT 1 FROM sys.objects WHERE principal_id IN (SELECT DatabaseId FROM @users))
    OR EXISTS (SELECT 1 FROM sys.database_permissions WHERE grantee_principal_id IN (SELECT DatabaseId FROM @users)
               AND (class<>0 OR permission_name<>N'CONNECT' OR state<>'G'))
    OR EXISTS (SELECT 1 FROM sys.server_permissions WHERE grantee_principal_id IN (SELECT ServerId FROM @users)
               AND (class<>100 OR permission_name<>N'CONNECT SQL' OR state<>'G'))
    THROW 51093, 'Provision Customers identities without pre-existing role memberships, ownership, or elevated grants.', 1;

-- A dedicated user still inherits public. Reject user-defined grants through public before adding roles.
IF EXISTS (
    SELECT 1
    FROM sys.database_permissions AS p
    LEFT JOIN sys.objects AS o ON p.class=1 AND p.major_id=o.object_id
    WHERE p.grantee_principal_id=DATABASE_PRINCIPAL_ID(N'public') AND p.state IN ('G','W')
      AND ((p.class=1 AND o.is_ms_shipped=0) OR p.class=3
           OR (p.class=0 AND p.permission_name NOT IN
               (N'CONNECT',N'VIEW ANY COLUMN ENCRYPTION KEY DEFINITION',N'VIEW ANY COLUMN MASTER KEY DEFINITION')))
)
    THROW 51095, 'Remove inherited application grants from public before provisioning Customers roles.', 1;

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
GRANT VIEW DEFINITION ON SCHEMA::[customers_messaging_archive] TO [orderpro_customers_migration_role];

DECLARE @marker nvarchar(1024);
SELECT @marker=CONVERT(nvarchar(36),@deployment)+N'|'+STRING_AGG(
    CONCAT(name,N':',principal_id,N':',CONVERT(varchar(172),sid,2),N':',CONVERT(varchar(23),create_date,121)),N'|')
    WITHIN GROUP (ORDER BY name)+N'|v2'
FROM sys.database_principals WHERE name IN (
    N'orderpro_customers_query_role',N'orderpro_customers_command_role',N'orderpro_customers_migration_role');
EXEC sys.sp_addextendedproperty @name=N'OrderPro.Customers.PermissionDeployment', @value=@marker;
COMMIT;
