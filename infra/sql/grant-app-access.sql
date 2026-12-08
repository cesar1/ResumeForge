-- Gives the web app's managed identity read/write access to the data, and nothing more: it can't change
-- the schema (the pipeline runs migrations as the SQL admin group). Safe to run on every deployment.
-- $(AppName) is the web app's name, which is also its managed identity's name in Microsoft Entra.
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$(AppName)')
    CREATE USER [$(AppName)] FROM EXTERNAL PROVIDER;

ALTER ROLE db_datareader ADD MEMBER [$(AppName)];
ALTER ROLE db_datawriter ADD MEMBER [$(AppName)];
