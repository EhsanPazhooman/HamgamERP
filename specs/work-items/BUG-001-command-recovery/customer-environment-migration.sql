BEGIN TRANSACTION;
CREATE TABLE [sales].[CustomerCreateEnvironment] (
    [Id] int NOT NULL,
    [Generation] uniqueidentifier NOT NULL,
    [Active] bit NOT NULL,
    [UpdatedAt] datetimeoffset NOT NULL,
    [UpdatedBy] varbinary(258) NOT NULL,
    CONSTRAINT [PK_CustomerCreateEnvironment] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_CustomerCreateEnvironment_Singleton] CHECK ([Id] = 1)
);

INSERT INTO [sales].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261129192628_AddCustomerCreateEnvironment', N'10.0.14');

COMMIT;
GO

