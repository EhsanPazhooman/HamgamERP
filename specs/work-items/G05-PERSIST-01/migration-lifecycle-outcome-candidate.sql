BEGIN TRANSACTION;
CREATE TABLE [party].[LifecycleCommandOutcomes] (
    [Id] bigint NOT NULL IDENTITY,
    [Scope] varbinary(max) NOT NULL,
    [Request] varbinary(max) NOT NULL,
    [Outcome] varbinary(max) NOT NULL,
    [Actor] nvarchar(max) NOT NULL,
    [CompletedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_LifecycleCommandOutcomes] PRIMARY KEY ([Id])
);

INSERT INTO [party].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261107090457_LifecycleOutcomeCandidate', N'10.0.14');

COMMIT;
GO
