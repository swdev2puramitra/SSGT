/*
  Adds columns needed to preserve current FW_Bills / FW_Bills_Items and
  FW_Invoice / FW_Invoice_Items data in the existing removed-document tables.
  Existing rows are preserved; new columns are nullable for backward compatibility.
*/
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.FW_Bills_Backup', N'U') IS NULL
    THROW 51000, 'dbo.FW_Bills_Backup does not exist.', 1;
IF OBJECT_ID(N'dbo.FW_Bills_Backup_Items', N'U') IS NULL
    THROW 51001, 'dbo.FW_Bills_Backup_Items does not exist.', 1;
IF OBJECT_ID(N'dbo.FW_Invoice_Removed', N'U') IS NULL
    THROW 51002, 'dbo.FW_Invoice_Removed does not exist.', 1;
IF OBJECT_ID(N'dbo.FW_Invoice_Removed_Items', N'U') IS NULL
    THROW 51003, 'dbo.FW_Invoice_Removed_Items does not exist.', 1;

-- Columns added to the active tables after the backup tables were introduced.
IF COL_LENGTH(N'dbo.FW_Bills_Backup', N'DispatchStatus') IS NULL
    ALTER TABLE dbo.FW_Bills_Backup ADD DispatchStatus CHAR(1) NULL;
IF COL_LENGTH(N'dbo.FW_Bills_Backup_Items', N'IsPriceModified') IS NULL
    ALTER TABLE dbo.FW_Bills_Backup_Items ADD IsPriceModified BIT NULL;
IF COL_LENGTH(N'dbo.FW_Bills_Backup_Items', N'IsPacked') IS NULL
    ALTER TABLE dbo.FW_Bills_Backup_Items ADD IsPacked BIT NULL;

IF COL_LENGTH(N'dbo.FW_Invoice_Removed', N'Invoice') IS NULL
    ALTER TABLE dbo.FW_Invoice_Removed ADD Invoice VARCHAR(20) NULL;
IF COL_LENGTH(N'dbo.FW_Invoice_Removed', N'WayBill') IS NULL
    ALTER TABLE dbo.FW_Invoice_Removed ADD WayBill VARCHAR(20) NULL;
IF COL_LENGTH(N'dbo.FW_Invoice_Removed', N'VehicleNo') IS NULL
    ALTER TABLE dbo.FW_Invoice_Removed ADD VehicleNo VARCHAR(10) NULL;
IF COL_LENGTH(N'dbo.FW_Invoice_Removed', N'OwnerName') IS NULL
    ALTER TABLE dbo.FW_Invoice_Removed ADD OwnerName VARCHAR(100) NULL;
IF COL_LENGTH(N'dbo.FW_Invoice_Removed', N'POS') IS NULL
    ALTER TABLE dbo.FW_Invoice_Removed ADD POS VARCHAR(10) NULL;
IF COL_LENGTH(N'dbo.FW_Invoice_Removed', N'StateCode') IS NULL
    ALTER TABLE dbo.FW_Invoice_Removed ADD StateCode VARCHAR(10) NULL;
IF COL_LENGTH(N'dbo.FW_Invoice_Removed', N'Pincode') IS NULL
    ALTER TABLE dbo.FW_Invoice_Removed ADD Pincode VARCHAR(6) NULL;
IF COL_LENGTH(N'dbo.FW_Invoice_Removed', N'Loc') IS NULL
    ALTER TABLE dbo.FW_Invoice_Removed ADD Loc VARCHAR(30) NULL;
IF COL_LENGTH(N'dbo.FW_Invoice_Removed', N'is_json') IS NULL
    ALTER TABLE dbo.FW_Invoice_Removed ADD is_json CHAR(1) NULL;

IF COL_LENGTH(N'dbo.FW_Invoice_Removed_Items', N'SellType') IS NULL
    ALTER TABLE dbo.FW_Invoice_Removed_Items ADD SellType INT NULL;
IF COL_LENGTH(N'dbo.FW_Invoice_Removed_Items', N'SellQty') IS NULL
    ALTER TABLE dbo.FW_Invoice_Removed_Items ADD SellQty INT NULL;
IF COL_LENGTH(N'dbo.FW_Invoice_Removed_Items', N'OriginalCost') IS NULL
    ALTER TABLE dbo.FW_Invoice_Removed_Items ADD OriginalCost DECIMAL(10,2) NULL;
IF COL_LENGTH(N'dbo.FW_Invoice_Removed_Items', N'IsPriceModified') IS NULL
    ALTER TABLE dbo.FW_Invoice_Removed_Items ADD IsPriceModified BIT NULL;

COMMIT TRANSACTION;
PRINT 'Backup-table schema is ready for bill and invoice deletion.';
