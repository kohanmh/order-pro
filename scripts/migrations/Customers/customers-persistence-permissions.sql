:ON ERROR EXIT
-- Set CustomersDatabase to the authorized database. Provision the corresponding server logins separately.
USE [$(CustomersDatabase)];
GO
SET XACT_ABORT ON;
IF DB_ID() <= 4 OR SCHEMA_ID(N'customers') IS NULL
    THROW 51080, 'Expected the owning Customers schema in a user database.', 1;
IF SUSER_ID(N'orderpro_customers_query') IS NULL
    OR SUSER_ID(N'orderpro_customers_command') IS NULL
    OR SUSER_ID(N'orderpro_customers_migration') IS NULL
    THROW 51081, 'Provision the three distinct Customers logins first.', 1;

BEGIN TRANSACTION;
IF DATABASE_PRINCIPAL_ID(N'orderpro_customers_query_role') IS NULL CREATE ROLE [orderpro_customers_query_role];
IF DATABASE_PRINCIPAL_ID(N'orderpro_customers_command_role') IS NULL CREATE ROLE [orderpro_customers_command_role];
IF DATABASE_PRINCIPAL_ID(N'orderpro_customers_migration_role') IS NULL CREATE ROLE [orderpro_customers_migration_role];

IF DATABASE_PRINCIPAL_ID(N'orderpro_customers_query') IS NULL
    CREATE USER [orderpro_customers_query] FOR LOGIN [orderpro_customers_query];
IF DATABASE_PRINCIPAL_ID(N'orderpro_customers_command') IS NULL
    CREATE USER [orderpro_customers_command] FOR LOGIN [orderpro_customers_command];
IF DATABASE_PRINCIPAL_ID(N'orderpro_customers_migration') IS NULL
    CREATE USER [orderpro_customers_migration] FOR LOGIN [orderpro_customers_migration];

IF NOT EXISTS (SELECT 1 FROM sys.database_role_members WHERE role_principal_id=DATABASE_PRINCIPAL_ID(N'orderpro_customers_query_role')
    AND member_principal_id=DATABASE_PRINCIPAL_ID(N'orderpro_customers_query'))
    ALTER ROLE [orderpro_customers_query_role] ADD MEMBER [orderpro_customers_query];
IF NOT EXISTS (SELECT 1 FROM sys.database_role_members WHERE role_principal_id=DATABASE_PRINCIPAL_ID(N'orderpro_customers_command_role')
    AND member_principal_id=DATABASE_PRINCIPAL_ID(N'orderpro_customers_command'))
    ALTER ROLE [orderpro_customers_command_role] ADD MEMBER [orderpro_customers_command];
IF NOT EXISTS (SELECT 1 FROM sys.database_role_members WHERE role_principal_id=DATABASE_PRINCIPAL_ID(N'orderpro_customers_migration_role')
    AND member_principal_id=DATABASE_PRINCIPAL_ID(N'orderpro_customers_migration'))
    ALTER ROLE [orderpro_customers_migration_role] ADD MEMBER [orderpro_customers_migration];

GRANT SELECT ON SCHEMA::[customers] TO [orderpro_customers_query_role];
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[customers] TO [orderpro_customers_command_role];
GRANT SELECT, INSERT, UPDATE, DELETE, ALTER, REFERENCES, VIEW DEFINITION ON SCHEMA::[customers] TO [orderpro_customers_migration_role];
GRANT CREATE TABLE TO [orderpro_customers_migration_role];
IF OBJECT_ID(N'customers.__EFMigrationsHistory', N'U') IS NOT NULL
    DENY INSERT, UPDATE, DELETE ON OBJECT::[customers].[__EFMigrationsHistory] TO [orderpro_customers_command_role];
COMMIT;
