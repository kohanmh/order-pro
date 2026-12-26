:ON ERROR EXIT
USE [$(CustomersDatabase)];
GO
SET XACT_ABORT ON;
DECLARE @deployment uniqueidentifier=TRY_CONVERT(uniqueidentifier,N'$(CustomersPermissionDeployment)');
IF @deployment IS NULL OR DB_ID() <= 4 OR SCHEMA_ID(N'customers') IS NULL
    THROW 51080, 'Expected a deployment GUID and the Customers schema in a user database.', 1;

BEGIN TRANSACTION;
DECLARE @lock int;
EXEC @lock=sys.sp_getapplock @Resource=N'OrderPro.Customers.PermissionDeployment', @LockMode=N'Exclusive',
    @LockOwner=N'Transaction', @LockTimeout=10000;
IF @lock < 0 THROW 51082, 'Could not lock the Customers permission deployment.', 1;
DECLARE @rolesIdentity nvarchar(1024);
SELECT @rolesIdentity=CONVERT(nvarchar(36),@deployment)+N'|'+STRING_AGG(
    CONCAT(name,N':',principal_id,N':',CONVERT(varchar(172),sid,2),N':',CONVERT(varchar(23),create_date,121)),N'|')
    WITHIN GROUP (ORDER BY name)
FROM sys.database_principals WHERE name IN (
    N'orderpro_customers_query_role',N'orderpro_customers_command_role',N'orderpro_customers_migration_role');
DECLARE @marker nvarchar(1024);
SELECT @marker=CONVERT(nvarchar(1024),value)
FROM sys.extended_properties WHERE class=0 AND name=N'OrderPro.Customers.PermissionDeployment';
IF @marker IS NULL OR @rolesIdentity IS NULL OR @marker NOT IN (@rolesIdentity,@rolesIdentity+N'|v2')
    THROW 51086, 'Deployment ownership is unverified. Roles and users will not be modified.', 1;

DECLARE @roles table (RoleId int NOT NULL PRIMARY KEY, MemberId int NOT NULL);
INSERT @roles VALUES
    (DATABASE_PRINCIPAL_ID(N'orderpro_customers_query_role'),DATABASE_PRINCIPAL_ID(N'orderpro_customers_query')),
    (DATABASE_PRINCIPAL_ID(N'orderpro_customers_command_role'),DATABASE_PRINCIPAL_ID(N'orderpro_customers_command')),
    (DATABASE_PRINCIPAL_ID(N'orderpro_customers_migration_role'),DATABASE_PRINCIPAL_ID(N'orderpro_customers_migration'));
IF EXISTS (SELECT 1 FROM sys.database_role_members AS memberships
    LEFT JOIN @roles AS owned ON memberships.role_principal_id=owned.RoleId AND memberships.member_principal_id=owned.MemberId
    WHERE (memberships.role_principal_id IN (SELECT RoleId FROM @roles) OR memberships.member_principal_id IN (SELECT RoleId FROM @roles))
        AND owned.RoleId IS NULL)
    OR EXISTS (SELECT RoleId,MemberId FROM @roles EXCEPT SELECT role_principal_id,member_principal_id FROM sys.database_role_members)
    THROW 51087, 'Role membership changed after deployment. Reconcile the unexpected changes before rollback.', 1;

DECLARE @query int=DATABASE_PRINCIPAL_ID(N'orderpro_customers_query_role'),
    @command int=DATABASE_PRINCIPAL_ID(N'orderpro_customers_command_role'),
    @migration int=DATABASE_PRINCIPAL_ID(N'orderpro_customers_migration_role'),
    @schema int=SCHEMA_ID(N'customers'), @archive int=SCHEMA_ID(N'customers_messaging_archive'),
    @history int=OBJECT_ID(N'customers.__EFMigrationsHistory',N'U');
DECLARE @expected table (Grantee int, Class tinyint, MajorId int NOT NULL, MinorId int, State char(1), PermissionName sysname);
INSERT @expected VALUES
 (@query,3,@schema,0,'G','SELECT'),
 (@command,3,@schema,0,'G','SELECT'),(@command,3,@schema,0,'G','INSERT'),
 (@command,3,@schema,0,'G','UPDATE'),(@command,3,@schema,0,'G','DELETE'),
 (@command,1,@history,0,'D','INSERT'),(@command,1,@history,0,'D','UPDATE'),(@command,1,@history,0,'D','DELETE'),
 (@migration,3,@schema,0,'G','SELECT'),(@migration,3,@schema,0,'G','INSERT'),(@migration,3,@schema,0,'G','UPDATE'),
 (@migration,3,@schema,0,'G','DELETE'),(@migration,3,@schema,0,'G','ALTER'),(@migration,3,@schema,0,'G','REFERENCES'),
 (@migration,3,@schema,0,'G','VIEW DEFINITION'),(@migration,0,0,0,'G','CREATE TABLE');
IF @marker=@rolesIdentity+N'|v2'
BEGIN
    IF @archive IS NULL THROW 51088, 'Customers archive schema changed after deployment.', 1;
    INSERT @expected VALUES (@migration,3,@archive,0,'G','VIEW DEFINITION');
END;
IF EXISTS (
    SELECT grantee_principal_id,class,major_id,minor_id,
           state COLLATE DATABASE_DEFAULT,permission_name COLLATE DATABASE_DEFAULT
    FROM sys.database_permissions
    WHERE grantee_principal_id IN (SELECT RoleId FROM @roles)
    EXCEPT SELECT Grantee,Class,MajorId,MinorId,State,PermissionName FROM @expected
)
OR EXISTS (
    SELECT Grantee,Class,MajorId,MinorId,State,PermissionName FROM @expected
    EXCEPT SELECT grantee_principal_id,class,major_id,minor_id,
                  state COLLATE DATABASE_DEFAULT,permission_name COLLATE DATABASE_DEFAULT
    FROM sys.database_permissions
)
    THROW 51088, 'Role permissions changed after deployment. Reconcile the unexpected changes before rollback.', 1;

ALTER ROLE [orderpro_customers_query_role] DROP MEMBER [orderpro_customers_query];
ALTER ROLE [orderpro_customers_command_role] DROP MEMBER [orderpro_customers_command];
ALTER ROLE [orderpro_customers_migration_role] DROP MEMBER [orderpro_customers_migration];
DROP ROLE [orderpro_customers_query_role];
DROP ROLE [orderpro_customers_command_role];
DROP ROLE [orderpro_customers_migration_role];
EXEC sys.sp_dropextendedproperty @name=N'OrderPro.Customers.PermissionDeployment';
COMMIT;
