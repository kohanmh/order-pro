:ON ERROR EXIT
USE [$(CustomersDatabase)];
GO
SET XACT_ABORT ON;
IF DB_ID() <= 4 OR SCHEMA_ID(N'customers') IS NULL
    THROW 51080, 'Expected the owning Customers schema in a user database.', 1;

BEGIN TRANSACTION;
DROP USER IF EXISTS [orderpro_customers_query];
DROP USER IF EXISTS [orderpro_customers_command];
DROP USER IF EXISTS [orderpro_customers_migration];
DROP ROLE IF EXISTS [orderpro_customers_query_role];
DROP ROLE IF EXISTS [orderpro_customers_command_role];
DROP ROLE IF EXISTS [orderpro_customers_migration_role];
COMMIT;
