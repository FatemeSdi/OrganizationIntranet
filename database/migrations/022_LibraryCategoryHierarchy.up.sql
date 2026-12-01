SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @lock int;
EXEC @lock = sys.sp_getapplock @Resource=N'OrganizationIntranet.SchemaMigration', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000;
IF @lock < 0 THROW 51000,'Cannot acquire schema migration lock.',1;
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaMigration WHERE MigrationId='021_AttendanceApplication')
    THROW 51000,'Apply 021_AttendanceApplication first.',1;
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaMigration WHERE MigrationId='022_LibraryCategoryHierarchy')
BEGIN
    IF COL_LENGTH('Lib.Category', 'CategoryParentId') IS NULL
        ALTER TABLE Lib.Category ADD CategoryParentId int NULL;
    IF OBJECT_ID(N'Lib.FK_LibCategory_Parent', N'F') IS NULL
        EXEC(N'ALTER TABLE Lib.Category WITH CHECK ADD CONSTRAINT FK_LibCategory_Parent
            FOREIGN KEY (CategoryParentId) REFERENCES Lib.Category(CategoryId)');
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('Lib.Category') AND name='IX_LibCategory_Parent')
        EXEC(N'CREATE INDEX IX_LibCategory_Parent ON Lib.Category(CategoryParentId)');
    INSERT dbo.SchemaMigration(MigrationId) VALUES ('022_LibraryCategoryHierarchy');
END;
COMMIT;
