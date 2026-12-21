BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [sales].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220183834_CloseUnusedCustomerOrderAcceptanceKeys'
)
BEGIN
    CREATE TABLE [sales].[ClosedCustomerOrderAcceptanceKeys] (
        [Company] varbinary(258) NOT NULL,
        [KeyHash] binary(32) NOT NULL,
        [KeyBytes] varbinary(max) NOT NULL,
        [RequestBytes] varbinary(max) NOT NULL,
        [OrderId] varbinary(258) NOT NULL,
        [Actor] varbinary(258) NOT NULL,
        [ClosedAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_ClosedCustomerOrderAcceptanceKeys] PRIMARY KEY ([Company], [KeyHash]),
        CONSTRAINT [FK_ClosedCustomerOrderAcceptanceKeys_CustomerOrders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [sales].[CustomerOrders] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [sales].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220183834_CloseUnusedCustomerOrderAcceptanceKeys'
)
BEGIN
    CREATE INDEX [IX_ClosedCustomerOrderAcceptanceKeys_OrderId] ON [sales].[ClosedCustomerOrderAcceptanceKeys] ([OrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [sales].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220183834_CloseUnusedCustomerOrderAcceptanceKeys'
)
BEGIN
    INSERT INTO [sales].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261220183834_CloseUnusedCustomerOrderAcceptanceKeys', N'10.0.14');
END;

COMMIT;
GO

