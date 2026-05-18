USE TSU_Project_Dashboard;
GO

MERGE dbo.Sections AS target
USING (VALUES
    (N'TSU',  N'TSU Flight', 1),
    (N'TSUI', N'TSUI', 2),
    (N'TSUL', N'TSUL', 3),
    (N'TSUS', N'TSUS', 4)
) AS source (SectionCode, SectionName, SortOrder)
ON target.SectionCode = source.SectionCode
WHEN MATCHED THEN
    UPDATE SET SectionName = source.SectionName, SortOrder = source.SortOrder
WHEN NOT MATCHED BY TARGET THEN
    INSERT (SectionCode, SectionName, SortOrder)
    VALUES (source.SectionCode, source.SectionName, source.SortOrder);
GO
