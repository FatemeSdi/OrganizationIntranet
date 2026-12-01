-- Data reconciliation for the imported legacy library on the original OrganizationIntranet database.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @lock int;
EXEC @lock = sys.sp_getapplock @Resource=N'OrganizationIntranet.SchemaMigration', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000;
IF @lock < 0 THROW 51000,'Cannot acquire library reconciliation lock.',1;
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaMigration WHERE MigrationId='022_LibraryCategoryHierarchy')
    THROW 51000,'Apply library category hierarchy first.',1;
IF (SELECT COUNT(*) FROM Lib.Category WHERE (CategoryId=23 AND Title=N'فرم های سازمانی')
    OR (CategoryId=24 AND Title=N'انتشارات و پشتیبانی') OR (CategoryId=25 AND Title=N'قوانین و مقررات')
    OR (CategoryId=45 AND Title=N'سیستم مدیریت امنیت اطلاعات')
    OR (CategoryId=69 AND Title=N'آرشیو اینترانت قبلی / فایل‌های بدون رکورد')) <> 5
    THROW 51000,'Unexpected legacy category identifiers.',1;
IF NOT EXISTS (SELECT 1 FROM Lib.Document WHERE CategoryId IN (37,3) AND Title LIKE N'%[[]رسانه 107]%')
   OR (SELECT COUNT(DISTINCT Title) FROM Lib.Document WHERE CategoryId IN (51,20)
       AND (Title LIKE N'%[[]رسانه 151]%' OR Title LIKE N'%[[]رسانه 152]%')) <> 2
    THROW 51000,'Unexpected legacy document assignments.',1;

DECLARE @merge TABLE (SourceId int PRIMARY KEY, TargetId int NOT NULL);
INSERT @merge VALUES (29,15),(30,16),(36,1),(37,3),(46,19),(51,20),(52,5),(53,6),
    (58,9),(59,8),(60,4),(61,2),(62,10),(63,11),(66,12),(67,21),(68,18);
DECLARE @layout TABLE (CategoryId int PRIMARY KEY, ParentId int NULL, SortOrder int, Title nvarchar(200) NULL);
INSERT @layout VALUES
    (25,NULL,10,NULL),(45,NULL,20,NULL),(23,NULL,30,NULL),(24,NULL,40,NULL),(26,NULL,50,NULL),(22,NULL,60,NULL),
    (1,25,10,NULL),(2,25,20,NULL),(3,25,30,NULL),(4,25,40,NULL),(5,25,50,NULL),(6,25,60,NULL),
    (57,25,70,N'ایثارگران'),(7,25,80,NULL),(35,25,90,N'قوانین و مقررات بندری و دریایی'),
    (18,45,10,NULL),(19,45,20,NULL),(47,45,30,N'بیانیه‌ها'),
    (50,45,40,N'خط‌مشی‌ها'),(20,45,50,NULL),(21,45,60,NULL),(48,45,70,N'ساختار سازمانی'),(49,45,80,N'نظامنامهٔ ISMS'),
    (15,23,10,NULL),(16,23,20,NULL),(17,23,30,NULL),(31,23,40,N'خدمات رفاهی'),(41,23,50,N'دریایی و بندری'),
    (10,24,10,NULL),(11,24,20,NULL),(9,24,30,NULL),(8,24,40,NULL),
    (64,24,50,N'تکنیک‌های شناسایی و نگارش دانش'),(65,24,60,N'راهنمای ثبت دانش و مستندات در سامانه'),
    (12,24,70,NULL),(13,24,80,NULL),(14,24,90,NULL),(32,24,100,N'آمار و عملکرد'),
    (33,24,110,N'صورتجلسات شورای بندر'),(34,24,120,N'نمونه قراردادها'),(42,24,130,N'مقالات'),
    (43,24,140,N'ماهنامه بندر و دریا'),(44,24,150,N'کتابچه تعرفه'),(54,24,160,N'شورای اداری'),
    (55,24,170,N'شورای واحد'),(56,24,180,N'گزارش عملکرد ادارات'),(69,24,190,N'آرشیو اینترانت قبلی / فایل‌های بدون رکورد'),
    (38,26,10,N'نظامنامه'),(39,26,20,N'روش‌های اجرایی عمومی'),(40,26,30,N'روش‌های اجرایی اختصاصی ادارات'),
    (27,22,10,N'اعلانات عمومی'),(28,22,20,N'اخبار');

IF EXISTS (SELECT 1 FROM @layout m LEFT JOIN Lib.Category c ON c.CategoryId=m.CategoryId WHERE c.CategoryId IS NULL)
 OR EXISTS (SELECT 1 FROM @merge m LEFT JOIN Lib.Category c ON c.CategoryId=m.SourceId WHERE c.CategoryId IS NULL)
 OR EXISTS (SELECT 1 FROM Lib.Category c JOIN @merge m ON m.SourceId=c.CategoryParentId)
    THROW 51000,'Missing categories or an unexpected child of a duplicate category.',1;

DECLARE @before bigint = (SELECT COUNT_BIG(*) FROM Lib.Document WITH (TABLOCKX, HOLDLOCK));
UPDATE d SET CategoryId=m.TargetId FROM Lib.Document d JOIN @merge m ON m.SourceId=d.CategoryId;
DECLARE @moved int=@@ROWCOUNT;
UPDATE c SET IsActive=0, CategoryParentId=NULL FROM Lib.Category c JOIN @merge m ON m.SourceId=c.CategoryId;
UPDATE c SET CategoryParentId=m.ParentId, DisplayOrder=m.SortOrder, Title=COALESCE(m.Title,c.Title),
    GroupCode=CASE WHEN c.CategoryId IN (18,19,20,21) THEN 'rules' ELSE c.GroupCode END
FROM Lib.Category c JOIN @layout m ON m.CategoryId=c.CategoryId;

IF EXISTS (SELECT 1 FROM Lib.Category c JOIN Lib.Category p ON p.CategoryId=c.CategoryParentId WHERE c.GroupCode<>p.GroupCode)
 OR @before<>(SELECT COUNT_BIG(*) FROM Lib.Document)
    THROW 51000,'Category or document reconciliation failed.',1;
COMMIT;
SELECT @moved AS MovedDocuments, @before AS TotalDocuments,
    (SELECT COUNT(*) FROM Lib.Category WHERE CategoryParentId IS NOT NULL) AS ChildCategories;
