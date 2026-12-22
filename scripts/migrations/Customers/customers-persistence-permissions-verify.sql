:ON ERROR EXIT
-- Run as an administrator who can inspect metadata and impersonate the dedicated pilot logins.
USE [$(CustomersDatabase)];
GO
SET NOCOUNT ON;
IF DB_ID() <= 4 OR SCHEMA_ID(N'customers') IS NULL
    THROW 51080, 'Expected the owning Customers schema in a user database.', 1;

DECLARE @schemas table (Name sysname);
INSERT @schemas SELECT name FROM sys.schemas WHERE name NOT IN (N'sys',N'INFORMATION_SCHEMA');
DECLARE @objects table (Name nvarchar(517), SchemaName sysname, ObjectType char(2));
INSERT @objects
SELECT QUOTENAME(s.name)+N'.'+QUOTENAME(o.name),s.name,o.type
FROM sys.objects AS o JOIN sys.schemas AS s ON s.schema_id=o.schema_id WHERE o.is_ms_shipped=0;
DECLARE @otherUsers table (Name sysname);
INSERT @otherUsers SELECT name FROM sys.database_principals WHERE type IN ('S','U','G','E','X') AND name<>N'guest';
DECLARE @otherLogins table (Name sysname);
INSERT @otherLogins SELECT name FROM sys.server_principals WHERE type IN ('S','U','G','E','X');
DECLARE @index int=1, @login sysname, @invalid bit;
WHILE @index <= 3
BEGIN
    SET @login=CASE @index WHEN 1 THEN N'orderpro_customers_query' WHEN 2 THEN N'orderpro_customers_command'
        ELSE N'orderpro_customers_migration' END;
    SET @invalid=0;

    EXECUTE AS LOGIN=@login;
    BEGIN TRY
        SELECT @login AS CheckedLogin,name AS EffectiveServerRoleOrGroup,type,usage FROM sys.login_token;
        SELECT @login AS CheckedLogin,name AS EffectiveDatabaseRoleOrGroup,type,usage FROM sys.user_token;
        IF USER_NAME()<>@login OR IS_SRVROLEMEMBER(N'sysadmin')<>0
            OR IS_ROLEMEMBER(N'db_owner')<>0 OR IS_ROLEMEMBER(N'db_securityadmin')<>0
            OR IS_ROLEMEMBER(N'db_datareader')<>0 OR IS_ROLEMEMBER(N'db_datawriter')<>0 OR IS_ROLEMEMBER(N'db_ddladmin')<>0
            OR EXISTS (SELECT 1 FROM sys.fn_my_permissions(NULL,N'SERVER')
                       WHERE permission_name NOT IN (N'CONNECT SQL',N'VIEW ANY DATABASE'))
            OR EXISTS (SELECT 1 FROM @otherLogins WHERE Name<>@login AND HAS_PERMS_BY_NAME(Name,N'LOGIN',N'IMPERSONATE')=1)
            OR EXISTS (SELECT 1 FROM @otherUsers WHERE Name<>@login AND HAS_PERMS_BY_NAME(Name,N'USER',N'IMPERSONATE')=1)
            OR EXISTS (SELECT 1 FROM sys.fn_my_permissions(NULL,N'DATABASE')
                       WHERE permission_name NOT IN (N'CONNECT',N'VIEW ANY COLUMN ENCRYPTION KEY DEFINITION',
                           N'VIEW ANY COLUMN MASTER KEY DEFINITION')
                         AND NOT (@index=3 AND permission_name=N'CREATE TABLE'))
            OR EXISTS (SELECT 1 FROM @schemas AS s CROSS APPLY sys.fn_my_permissions(QUOTENAME(s.Name),N'SCHEMA') AS p
                       WHERE (s.Name<>N'customers' AND p.permission_name IN (N'SELECT',N'INSERT',N'UPDATE',N'DELETE',N'EXECUTE',N'ALTER',N'CONTROL'))
                          OR (s.Name=N'customers' AND p.permission_name IN (N'EXECUTE',N'CONTROL')))
            OR EXISTS (SELECT 1 FROM @objects AS o CROSS APPLY sys.fn_my_permissions(o.Name,N'OBJECT') AS p
                       WHERE p.permission_name IN (N'EXECUTE',N'CONTROL',N'TAKE OWNERSHIP')
                          OR (o.SchemaName<>N'customers' AND p.permission_name IN (N'SELECT',N'INSERT',N'UPDATE',N'DELETE',N'ALTER'))
                          OR (@index=1 AND p.permission_name IN (N'INSERT',N'UPDATE',N'DELETE',N'ALTER'))
                          OR (@index=2 AND p.permission_name=N'ALTER'))
            OR COALESCE(HAS_PERMS_BY_NAME(N'customers',N'SCHEMA',N'SELECT'),0)<>1
            OR COALESCE(HAS_PERMS_BY_NAME(N'customers',N'SCHEMA',N'INSERT'),0)<>IIF(@index=1,0,1)
            OR COALESCE(HAS_PERMS_BY_NAME(N'customers',N'SCHEMA',N'UPDATE'),0)<>IIF(@index=1,0,1)
            OR COALESCE(HAS_PERMS_BY_NAME(N'customers',N'SCHEMA',N'DELETE'),0)<>IIF(@index=1,0,1)
            OR COALESCE(HAS_PERMS_BY_NAME(N'customers',N'SCHEMA',N'ALTER'),0)<>IIF(@index=3,1,0)
            OR (@index=3 AND COALESCE(HAS_PERMS_BY_NAME(DB_NAME(),N'DATABASE',N'CREATE TABLE'),0)<>1)
            OR (@index=2 AND EXISTS (SELECT 1 FROM sys.fn_my_permissions(N'customers.__EFMigrationsHistory',N'OBJECT')
                                     WHERE permission_name IN (N'INSERT',N'UPDATE',N'DELETE')))
            SET @invalid=1;
        REVERT;
    END TRY
    BEGIN CATCH
        REVERT;
        THROW;
    END CATCH;
    IF @invalid=1 THROW 51089, 'Effective permissions exceed the dedicated Customers role or lack required access.', 1;
    SET @index+=1;
END;

-- A schema-qualified name alone cannot prove isolation through synonyms or SQL module dependencies.
SELECT QUOTENAME(SCHEMA_NAME(o.schema_id))+N'.'+QUOTENAME(o.name) AS ObjectNeedingReview,
    d.referenced_server_name,d.referenced_database_name,d.referenced_schema_name,d.referenced_entity_name
FROM sys.objects AS o LEFT JOIN sys.sql_expression_dependencies AS d ON d.referencing_id=o.object_id
WHERE o.schema_id=SCHEMA_ID(N'customers') AND o.type IN ('SN','V','FN','IF','TF','FS','FT');
IF EXISTS (SELECT 1 FROM sys.synonyms WHERE schema_id=SCHEMA_ID(N'customers'))
    OR EXISTS (SELECT 1 FROM sys.external_tables WHERE schema_id=SCHEMA_ID(N'customers'))
    OR EXISTS (SELECT 1 FROM sys.objects WHERE schema_id=SCHEMA_ID(N'customers') AND type IN ('FS','FT'))
    OR EXISTS (SELECT 1 FROM sys.sql_expression_dependencies AS d JOIN sys.objects AS o ON o.object_id=d.referencing_id
               WHERE o.schema_id=SCHEMA_ID(N'customers') AND o.type IN ('V','FN','IF','TF','FS','FT')
                 AND (d.referenced_server_name IS NOT NULL OR d.referenced_database_name IS NOT NULL
                      OR COALESCE(d.referenced_schema_name,OBJECT_SCHEMA_NAME(d.referenced_id),N'')<>N'customers'))
    THROW 51090, 'A Customers indirect object requires review before claiming schema isolation.', 1;
