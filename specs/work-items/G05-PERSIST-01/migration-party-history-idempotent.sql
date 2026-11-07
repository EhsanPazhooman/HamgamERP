IF OBJECT_ID(N'[party].[__EFMigrationsHistory]') IS NULL
BEGIN
    IF SCHEMA_ID(N'party') IS NULL EXEC(N'CREATE SCHEMA [party];');
    CREATE TABLE [party].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [party].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106130955_InitialPartyRelationship'
)
BEGIN
    IF SCHEMA_ID(N'party') IS NULL EXEC(N'CREATE SCHEMA [party];');
END;

IF NOT EXISTS (
    SELECT * FROM [party].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106130955_InitialPartyRelationship'
)
BEGIN
    CREATE TABLE [party].[CustomerRelationships] (
        [Id] varbinary(258) NOT NULL,
        [CompanyKey] varbinary(258) NOT NULL,
        [PartyKind] tinyint NOT NULL,
        [PartyKey] varbinary(258) NOT NULL,
        [State] int NOT NULL,
        [Version] rowversion NOT NULL,
        CONSTRAINT [PK_CustomerRelationships] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Relationship_Kind] CHECK ([PartyKind] IN (1, 2)),
        CONSTRAINT [CK_Relationship_State] CHECK ([State] IN (0, 1))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [party].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106130955_InitialPartyRelationship'
)
BEGIN
    CREATE TABLE [party].[CustomerRelationshipHistory] (
        [Id] bigint NOT NULL IDENTITY,
        [RelationshipId] varbinary(258) NOT NULL,
        [State] int NOT NULL,
        [Actor] nvarchar(max) NOT NULL,
        [At] datetimeoffset NOT NULL,
        CONSTRAINT [PK_CustomerRelationshipHistory] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CustomerRelationshipHistory_CustomerRelationships_RelationshipId] FOREIGN KEY ([RelationshipId]) REFERENCES [party].[CustomerRelationships] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [party].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106130955_InitialPartyRelationship'
)
BEGIN
    CREATE INDEX [IX_CustomerRelationshipHistory_RelationshipId] ON [party].[CustomerRelationshipHistory] ([RelationshipId]);
END;

IF NOT EXISTS (
    SELECT * FROM [party].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106130955_InitialPartyRelationship'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CustomerRelationships_CompanyKey_PartyKind_PartyKey] ON [party].[CustomerRelationships] ([CompanyKey], [PartyKind], [PartyKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [party].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261106130955_InitialPartyRelationship'
)
BEGIN
    INSERT INTO [party].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261106130955_InitialPartyRelationship', N'10.0.14');
END;

COMMIT;
GO
