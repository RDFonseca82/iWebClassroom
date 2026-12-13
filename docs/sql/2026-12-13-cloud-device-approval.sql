/* iWebClassroom Cloud - aprovação de dispositivos Cloud
   SQL Server, execução idempotente.
   Execute na base de dados do portal cloud antes de aprovar agentes novos. */

SET XACT_ABORT ON;
BEGIN TRANSACTION;

/* Os dispositivos Cloud ainda não têm escola_server_id. */
DECLARE @schoolServerForeignKey sysname;
SELECT TOP (1) @schoolServerForeignKey = fk.name
FROM sys.foreign_keys AS fk
INNER JOIN sys.foreign_key_columns AS fkc ON fkc.constraint_object_id = fk.object_id
INNER JOIN sys.columns AS parentColumn
    ON parentColumn.object_id = fkc.parent_object_id
   AND parentColumn.column_id = fkc.parent_column_id
WHERE fk.parent_object_id = OBJECT_ID(N'dbo.school_devices')
  AND parentColumn.name = N'school_server_id';

IF @schoolServerForeignKey IS NOT NULL
BEGIN
    DECLARE @dropConstraintSql NVARCHAR(512);
    SET @dropConstraintSql = N'ALTER TABLE dbo.school_devices DROP CONSTRAINT ' + QUOTENAME(@schoolServerForeignKey) + N';';
    EXEC sys.sp_executesql @dropConstraintSql;
END;

IF COL_LENGTH(N'dbo.school_devices', N'school_server_id') IS NOT NULL
BEGIN
    ALTER TABLE dbo.school_devices ALTER COLUMN school_server_id BIGINT NULL;
END;

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE parent_object_id = OBJECT_ID(N'dbo.school_devices')
      AND name = N'FK_school_devices_school_server'
)
BEGIN
    ALTER TABLE dbo.school_devices
        ADD CONSTRAINT FK_school_devices_school_server
        FOREIGN KEY (school_server_id) REFERENCES dbo.school_servers(id);
END;

IF COL_LENGTH(N'dbo.school_devices', N'approved_at') IS NULL
BEGIN
    ALTER TABLE dbo.school_devices ADD approved_at DATETIME2(0) NULL;
END;

IF COL_LENGTH(N'dbo.school_devices', N'approved_by_user_id') IS NULL
BEGIN
    ALTER TABLE dbo.school_devices ADD approved_by_user_id BIGINT NULL;
END;

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys
    WHERE parent_object_id = OBJECT_ID(N'dbo.school_devices')
      AND name = N'FK_school_devices_approved_by_user'
)
BEGIN
    ALTER TABLE dbo.school_devices
        ADD CONSTRAINT FK_school_devices_approved_by_user
        FOREIGN KEY (approved_by_user_id) REFERENCES dbo.users(id);
END;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.school_devices')
      AND name = N'school_devices_approved_at_index'
)
BEGIN
    EXEC sys.sp_executesql N'
        CREATE INDEX school_devices_approved_at_index
            ON dbo.school_devices(approved_at);';
END;

/* Executar dinamicamente: a coluna approved_at pode ter sido criada neste lote. */
EXEC sys.sp_executesql N'
    UPDATE dbo.school_devices
    SET approved_at = COALESCE(approved_at, SYSUTCDATETIME())
    WHERE school_server_id IS NOT NULL;';

COMMIT TRANSACTION;
