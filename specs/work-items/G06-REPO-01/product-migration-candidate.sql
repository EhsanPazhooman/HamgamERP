IF OBJECT_ID(N'[product].[__EFMigrationsHistory]') IS NULL
BEGIN
    IF SCHEMA_ID(N'product') IS NULL EXEC(N'CREATE SCHEMA [product];');
    CREATE TABLE [product].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF SCHEMA_ID(N'product') IS NULL EXEC(N'CREATE SCHEMA [product];');

CREATE TABLE [product].[Products] (
    [Id] varbinary(258) NOT NULL,
    [CompanyKey] varbinary(258) NOT NULL,
    [Kind] int NOT NULL,
    CONSTRAINT [PK_Products] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Products_Kind] CHECK ([Kind] IN (1, 2))
);

INSERT INTO [product].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261107201031_InitialProductCandidate', N'10.0.14');

COMMIT;
GO
