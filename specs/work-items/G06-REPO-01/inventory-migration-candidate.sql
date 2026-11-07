IF OBJECT_ID(N'[inventory].[__EFMigrationsHistory]') IS NULL
BEGIN
    IF SCHEMA_ID(N'inventory') IS NULL EXEC(N'CREATE SCHEMA [inventory];');
    CREATE TABLE [inventory].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF SCHEMA_ID(N'inventory') IS NULL EXEC(N'CREATE SCHEMA [inventory];');

CREATE TABLE [inventory].[Warehouses] (
    [Id] varbinary(258) NOT NULL,
    [CompanyKey] varbinary(258) NOT NULL,
    CONSTRAINT [PK_Warehouses] PRIMARY KEY ([Id])
);

INSERT INTO [inventory].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261107201031_InitialWarehouseCandidate', N'10.0.14');

COMMIT;
GO
