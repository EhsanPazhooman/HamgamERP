BEGIN TRANSACTION;
CREATE TABLE [sales].[CustomerCreateIntents] (
    [Company] varbinary(258) NOT NULL,
    [KeyHash] binary(32) NOT NULL,
    [KeyBytes] varbinary(max) NOT NULL,
    [Actor] varbinary(258) NOT NULL,
    [RequestBytes] varbinary(max) NULL,
    [BindingVersion] int NULL,
    [EnvironmentId] uniqueidentifier NOT NULL,
    [Generation] bigint NOT NULL,
    [State] int NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [ReconciledAt] datetimeoffset NULL,
    [ReconciledBy] varbinary(258) NULL,
    CONSTRAINT [PK_CustomerCreateIntents] PRIMARY KEY ([Company], [KeyHash]),
    CONSTRAINT [CK_CustomerCreateIntents_Evidence] CHECK (([State] IN (0,1) AND [RequestBytes] IS NOT NULL AND [BindingVersion] IS NOT NULL) OR [State] = 2),
    CONSTRAINT [CK_CustomerCreateIntents_Generation] CHECK ([Generation] >= 0),
    CONSTRAINT [CK_CustomerCreateIntents_State] CHECK ([State] IN (0,1,2))
);

INSERT INTO [sales].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261129183635_AddCustomerCreateIntentModel', N'10.0.14');

COMMIT;
GO

