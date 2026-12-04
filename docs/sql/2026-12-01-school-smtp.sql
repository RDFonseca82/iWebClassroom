/*
  iWebClassroom Cloud - SMTP configuration per school.
  SQL Server / Azure SQL. Safe to run more than once.

  smtp_password must contain a value encrypted by Laravel Crypt; never store the
  clear-text password directly in this table.
*/

IF OBJECT_ID(N'dbo.schools', N'U') IS NULL
BEGIN
    THROW 50001, 'The dbo.schools table does not exist.', 1;
END;
GO

IF COL_LENGTH(N'dbo.schools', N'smtp_enabled') IS NULL
    ALTER TABLE dbo.schools ADD smtp_enabled BIT NOT NULL
        CONSTRAINT DF_schools_smtp_enabled DEFAULT 0;
GO

IF COL_LENGTH(N'dbo.schools', N'smtp_host') IS NULL
    ALTER TABLE dbo.schools ADD smtp_host NVARCHAR(255) NULL;
GO

IF COL_LENGTH(N'dbo.schools', N'smtp_port') IS NULL
    ALTER TABLE dbo.schools ADD smtp_port INT NULL;
GO

IF COL_LENGTH(N'dbo.schools', N'smtp_encryption') IS NULL
    ALTER TABLE dbo.schools ADD smtp_encryption NVARCHAR(20) NULL;
GO

IF COL_LENGTH(N'dbo.schools', N'smtp_username') IS NULL
    ALTER TABLE dbo.schools ADD smtp_username NVARCHAR(255) NULL;
GO

IF COL_LENGTH(N'dbo.schools', N'smtp_password') IS NULL
    ALTER TABLE dbo.schools ADD smtp_password NVARCHAR(MAX) NULL;
GO

IF COL_LENGTH(N'dbo.schools', N'smtp_from_address') IS NULL
    ALTER TABLE dbo.schools ADD smtp_from_address NVARCHAR(255) NULL;
GO

IF COL_LENGTH(N'dbo.schools', N'smtp_from_name') IS NULL
    ALTER TABLE dbo.schools ADD smtp_from_name NVARCHAR(255) NULL;
GO

IF COL_LENGTH(N'dbo.schools', N'smtp_verified_at') IS NULL
    ALTER TABLE dbo.schools ADD smtp_verified_at DATETIMEOFFSET(7) NULL;
GO

IF COL_LENGTH(N'dbo.schools', N'smtp_last_tested_at') IS NULL
    ALTER TABLE dbo.schools ADD smtp_last_tested_at DATETIMEOFFSET(7) NULL;
GO

IF COL_LENGTH(N'dbo.schools', N'smtp_last_test_error') IS NULL
    ALTER TABLE dbo.schools ADD smtp_last_test_error NVARCHAR(2000) NULL;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.schools')
      AND name = N'CK_schools_smtp_port'
)
BEGIN
    ALTER TABLE dbo.schools ADD CONSTRAINT CK_schools_smtp_port
        CHECK (smtp_port IS NULL OR smtp_port BETWEEN 1 AND 65535);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.schools')
      AND name = N'CK_schools_smtp_encryption'
)
BEGIN
    ALTER TABLE dbo.schools ADD CONSTRAINT CK_schools_smtp_encryption
        CHECK (smtp_encryption IS NULL OR smtp_encryption IN (N'tls', N'ssl', N'none'));
END;
GO
