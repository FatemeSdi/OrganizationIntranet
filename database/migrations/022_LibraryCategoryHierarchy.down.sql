SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @lock int;
EXEC @lock = sys.sp_getapplock @Resource=N'OrganizationIntranet.SchemaMigration', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000;
IF @lock < 0 THROW 51000,'Cannot acquire schema migration lock.',1;
IF EXISTS (SELECT 1 FROM dbo.SchemaMigration WHERE MigrationId='022_LibraryCategoryHierarchy')
BEGIN
    EXEC(N'IF EXISTS (SELECT 1 FROM Lib.Category WHERE CategoryParentId IS NOT NULL)
        THROW 51000,''Category hierarchy contains data.'',1;');
    DROP INDEX IX_LibCategory_Parent ON Lib.Category;
    ALTER TABLE Lib.Category DROP CONSTRAINT FK_LibCategory_Parent;
    ALTER TABLE Lib.Category DROP COLUMN CategoryParentId;
    DELETE dbo.SchemaMigration WHERE MigrationId='022_LibraryCategoryHierarchy';
END;
COMMIT;
