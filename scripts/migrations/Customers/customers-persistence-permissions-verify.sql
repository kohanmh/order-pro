:ON ERROR EXIT
USE [$(CustomersDatabase)];
GO

DECLARE @invalid bit;
EXECUTE AS USER = N'orderpro_customers_query';
SET @invalid = CASE WHEN IS_ROLEMEMBER(N'db_owner') = 0
    AND IS_ROLEMEMBER(N'db_datareader') = 0 AND IS_ROLEMEMBER(N'db_datawriter') = 0
    AND IS_ROLEMEMBER(N'db_ddladmin') = 0
    AND HAS_PERMS_BY_NAME(N'customers', N'SCHEMA', N'SELECT') = 1
    AND HAS_PERMS_BY_NAME(N'customers', N'SCHEMA', N'INSERT') = 0
    AND HAS_PERMS_BY_NAME(N'customers', N'SCHEMA', N'UPDATE') = 0
    AND HAS_PERMS_BY_NAME(N'customers', N'SCHEMA', N'DELETE') = 0
    AND HAS_PERMS_BY_NAME(N'customers', N'SCHEMA', N'ALTER') = 0
    AND HAS_PERMS_BY_NAME(N'customers', N'SCHEMA', N'EXECUTE') = 0
    AND HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'CREATE TABLE') = 0 THEN 0 ELSE 1 END;
REVERT;
IF @invalid = 1 THROW 51082, 'Incorrect effective Customers query permissions.', 1;

EXECUTE AS USER = N'orderpro_customers_command';
SET @invalid = CASE WHEN IS_ROLEMEMBER(N'db_owner') = 0
    AND IS_ROLEMEMBER(N'db_datareader') = 0 AND IS_ROLEMEMBER(N'db_datawriter') = 0
    AND IS_ROLEMEMBER(N'db_ddladmin') = 0
    AND HAS_PERMS_BY_NAME(N'customers', N'SCHEMA', N'SELECT') = 1
    AND HAS_PERMS_BY_NAME(N'customers', N'SCHEMA', N'INSERT') = 1
    AND HAS_PERMS_BY_NAME(N'customers', N'SCHEMA', N'UPDATE') = 1
    AND HAS_PERMS_BY_NAME(N'customers', N'SCHEMA', N'DELETE') = 1
    AND HAS_PERMS_BY_NAME(N'customers', N'SCHEMA', N'ALTER') = 0
    AND HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'CREATE TABLE') = 0 THEN 0 ELSE 1 END;
REVERT;
IF @invalid = 1 THROW 51083, 'Incorrect effective Customers command permissions.', 1;

EXECUTE AS USER = N'orderpro_customers_migration';
SET @invalid = CASE WHEN IS_ROLEMEMBER(N'db_owner') = 0
    AND IS_ROLEMEMBER(N'db_ddladmin') = 0
    AND HAS_PERMS_BY_NAME(N'customers', N'SCHEMA', N'ALTER') = 1
    AND HAS_PERMS_BY_NAME(N'customers', N'SCHEMA', N'UPDATE') = 1
    AND HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'CREATE TABLE') = 1 THEN 0 ELSE 1 END;
REVERT;
IF @invalid = 1 THROW 51084, 'Incorrect effective Customers migration permissions.', 1;
