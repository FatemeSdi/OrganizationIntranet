SELECT COL_LENGTH('Lib.Category','CategoryParentId') AS ParentColumnBytes,
    OBJECT_ID('Lib.FK_LibCategory_Parent','F') AS ParentForeignKey,
    (SELECT COUNT(*) FROM Lib.Category c JOIN Lib.Category p ON p.CategoryId=c.CategoryParentId
     WHERE c.GroupCode<>p.GroupCode OR c.CategoryId=p.CategoryId) AS InvalidParentLinks;
