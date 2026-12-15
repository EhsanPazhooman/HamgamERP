SET NOCOUNT ON;
SET XACT_ABORT ON;
IF @@SERVERNAME <> N'DESKTOP-6BCK795' OR DB_NAME() <> N'HamgamERP'
    THROW 51000, 'Unexpected test database.', 1;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
BEGIN TRANSACTION;
DECLARE @company varbinary(258) = CONVERT(varbinary(258),NEWID());
DECLARE @key varbinary(max) = CONVERT(varbinary(max),NEWID());
DECLARE @hash binary(32) = HASHBYTES('SHA2_256',@key);
DECLARE @actor varbinary(258) = 0x010203;
DECLARE @environment uniqueidentifier = NEWID();
SELECT [State] FROM [sales].[CustomerCreateIntents] WITH (UPDLOCK,HOLDLOCK) WHERE [Company]=@company AND [KeyHash]=@hash;
INSERT INTO [sales].[CustomerCreateIntents] ([Company],[KeyHash],[KeyBytes],[Actor],[EnvironmentId],[Generation],[State],[CreatedAt],[ReconciledAt],[ReconciledBy]) VALUES (@company,@hash,@key,@actor,@environment,1,2,SYSDATETIMEOFFSET(),SYSDATETIMEOFFSET(),@actor);
IF NOT EXISTS(SELECT 1 FROM [sales].[CustomerCreateIntents] WHERE [Company]=@company AND [KeyHash]=@hash AND [State]=2 AND [Generation]=1 AND [RequestBytes] IS NULL) THROW 51001, 'Negative identity was not stored.', 1;
IF EXISTS(SELECT 1 FROM [sales].[CustomerCreateIntents] WHERE [Company]=@company AND [KeyHash]=@hash AND [State]=0 AND [Generation]=0) THROW 51002, 'Fenced identity erroneously executable.', 1;
ROLLBACK TRANSACTION;
IF EXISTS(SELECT 1 FROM [sales].[CustomerCreateIntents] WHERE [Company]=@company AND [KeyHash]=@hash) THROW 51003, 'Rollback failed.', 1;
PRINT 'PASS: negative identity persisted in transaction and rollback removed fixture';
