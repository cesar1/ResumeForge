-- Gives the web app's managed identity read/write access to the data, and nothing more: it can't change
-- the schema (the pipeline runs migrations as the SQL admin group). Safe to run on every deployment.
-- $(AppName) is the identity's name; $(Sid) is its client ID as binary. WITH SID avoids FROM EXTERNAL
-- PROVIDER, which would need the SQL server to read Microsoft Entra when a service principal runs it.
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$(AppName)')
    CREATE USER [$(AppName)] WITH SID = $(Sid), TYPE = E;

ALTER ROLE db_datareader ADD MEMBER [$(AppName)];
ALTER ROLE db_datawriter ADD MEMBER [$(AppName)];
