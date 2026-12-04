/*
  iWebClassroom Cloud - optional annual device modules.
  SQL Server / Azure SQL. Safe to run more than once.

  The canonical copy to execute is maintained with the Laravel portal at:
  database/sqlserver/012_license_modules.sql
*/

SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.partner_proposals', N'U') IS NULL
    THROW 50001, 'The dbo.partner_proposals table does not exist.', 1;

IF OBJECT_ID(N'dbo.school_licenses', N'U') IS NULL
    THROW 50002, 'The dbo.school_licenses table does not exist.', 1;

IF OBJECT_ID(N'dbo.license_modules', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.license_modules (
        id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_license_modules PRIMARY KEY,
        code NVARCHAR(64) NOT NULL CONSTRAINT UQ_license_modules_code UNIQUE,
        name NVARCHAR(160) NOT NULL,
        annual_price DECIMAL(12,2) NOT NULL,
        currency NCHAR(3) NOT NULL CONSTRAINT DF_license_modules_currency DEFAULT N'EUR',
        is_active BIT NOT NULL CONSTRAINT DF_license_modules_active DEFAULT 1,
        is_available BIT NOT NULL CONSTRAINT DF_license_modules_available DEFAULT 0,
        created_at DATETIME2(0) NULL,
        updated_at DATETIME2(0) NULL
    );
END;

IF OBJECT_ID(N'dbo.partner_proposal_modules', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.partner_proposal_modules (
        id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_partner_proposal_modules PRIMARY KEY,
        partner_proposal_id BIGINT NOT NULL,
        license_module_id BIGINT NOT NULL,
        code NVARCHAR(64) NOT NULL,
        name NVARCHAR(160) NOT NULL,
        annual_price DECIMAL(12,2) NOT NULL,
        currency NCHAR(3) NOT NULL CONSTRAINT DF_partner_proposal_modules_currency DEFAULT N'EUR',
        created_at DATETIME2(0) NULL,
        updated_at DATETIME2(0) NULL,
        CONSTRAINT UQ_partner_proposal_modules UNIQUE (partner_proposal_id, license_module_id),
        CONSTRAINT FK_partner_proposal_modules_proposal FOREIGN KEY (partner_proposal_id) REFERENCES dbo.partner_proposals(id) ON DELETE CASCADE,
        CONSTRAINT FK_partner_proposal_modules_module FOREIGN KEY (license_module_id) REFERENCES dbo.license_modules(id)
    );
END;

IF OBJECT_ID(N'dbo.school_license_modules', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.school_license_modules (
        id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_school_license_modules PRIMARY KEY,
        school_license_id BIGINT NOT NULL,
        license_module_id BIGINT NOT NULL,
        code NVARCHAR(64) NOT NULL,
        name NVARCHAR(160) NOT NULL,
        status NVARCHAR(32) NOT NULL CONSTRAINT DF_school_license_modules_status DEFAULT N'active',
        starts_at DATETIME2(0) NOT NULL,
        expires_at DATETIME2(0) NOT NULL,
        annual_price DECIMAL(12,2) NOT NULL,
        currency NCHAR(3) NOT NULL CONSTRAINT DF_school_license_modules_currency DEFAULT N'EUR',
        created_at DATETIME2(0) NULL,
        updated_at DATETIME2(0) NULL,
        CONSTRAINT UQ_school_license_modules UNIQUE (school_license_id, license_module_id),
        CONSTRAINT FK_school_license_modules_license FOREIGN KEY (school_license_id) REFERENCES dbo.school_licenses(id) ON DELETE CASCADE,
        CONSTRAINT FK_school_license_modules_module FOREIGN KEY (license_module_id) REFERENCES dbo.license_modules(id)
    );
    CREATE INDEX IX_school_license_modules_status ON dbo.school_license_modules(status);
END;

MERGE dbo.license_modules AS target
USING (VALUES
    (N'agents-macos-ipados', N'Agentes macOS / iPadOS', CAST(200.00 AS DECIMAL(12,2))),
    (N'agents-android', N'Agentes Android', CAST(200.00 AS DECIMAL(12,2)))
) AS source(code, name, annual_price)
ON target.code = source.code
WHEN MATCHED THEN UPDATE SET name = source.name, annual_price = source.annual_price, currency = N'EUR', is_active = 1, updated_at = SYSUTCDATETIME()
WHEN NOT MATCHED THEN INSERT (code, name, annual_price, currency, is_active, is_available, created_at, updated_at)
VALUES (source.code, source.name, source.annual_price, N'EUR', 1, 0, SYSUTCDATETIME(), SYSUTCDATETIME());

IF OBJECT_ID(N'dbo.school_devices', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.school_devices', N'client_platform') IS NULL
BEGIN
    ALTER TABLE dbo.school_devices ADD client_platform NVARCHAR(20) NOT NULL CONSTRAINT DF_school_devices_client_platform DEFAULT N'windows';
    CREATE INDEX IX_school_devices_client_platform ON dbo.school_devices(client_platform);
END;

COMMIT TRANSACTION;
