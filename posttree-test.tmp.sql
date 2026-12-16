SET NOCOUNT ON;
DECLARE @Caught BIT;
SET @Caught = 0;
BEGIN TRY
	EXEC [content].[CreatePostTree] @Seed = NULL;
END TRY
BEGIN CATCH
	IF ERROR_NUMBER() <> 50001 THROW;
	SET @Caught = 1;
END CATCH;
IF @Caught = 0 THROW 51001, 'NULL seed was not rejected.', 1;

SET @Caught = 0;
BEGIN TRY
	EXEC [content].[CreatePostTree] @Seed = 42, @MaxChildren = 11;
END TRY
BEGIN CATCH
	IF ERROR_NUMBER() <> 50002 THROW;
	SET @Caught = 1;
END CATCH;
IF @Caught = 0 THROW 51002, 'MaxChildren limit was not enforced.', 1;

SET @Caught = 0;
BEGIN TRY
	EXEC [content].[CreatePostTree] @Seed = 42, @MaxDepth = -1;
END TRY
BEGIN CATCH
	IF ERROR_NUMBER() <> 50003 THROW;
	SET @Caught = 1;
END CATCH;
IF @Caught = 0 THROW 51003, 'MaxDepth limit was not enforced.', 1;

DECLARE @Before BIGINT = (SELECT COUNT_BIG(*) FROM [content].[Posts]);
EXEC [content].[CreatePostTree] @Seed = 42, @MaxDepth = 0;
IF (SELECT COUNT_BIG(*) FROM [content].[Posts]) <> @Before THROW 51004, 'Zero depth inserted posts.', 1;
EXEC [content].[CreatePostTree] @Seed = 42, @MaxChildren = 0;
IF (SELECT COUNT_BIG(*) FROM [content].[Posts]) <> @Before THROW 51005, 'Zero children inserted posts.', 1;

EXEC [content].[CreatePostTree] @Seed = -42, @MaxChildren = 4, @MaxDepth = 3;
IF (SELECT COUNT_BIG(*) FROM [content].[Posts] WHERE [PostId] > 102) = 0 THROW 51006, 'Expected generated posts.', 1;
DECLARE @Generated BIGINT = (SELECT COUNT_BIG(*) FROM [content].[Posts] WHERE [PostId] > 102);
PRINT 'ACTUAL_GENERATED=' + CONVERT(VARCHAR(20), @Generated);
IF EXISTS (SELECT 1 FROM [content].[Posts] WHERE [ParentPostId] IN (1, 100, 101))
	AND EXISTS (SELECT 1 FROM [content].[Posts] WHERE [ParentPostId] IN (1, 100, 101) AND [PostId] > 102)
	THROW 51008, 'Deleted subtree received generated replies.', 1;
IF EXISTS (SELECT 1 FROM [content].[Posts] WHERE [ParentPostId] = 2 AND [PostId] > 102)
	THROW 51009, 'Deleted existing child did not prevent new siblings.', 1;
IF EXISTS
(
	SELECT 1 FROM [content].[Posts] AS [Child]
	INNER JOIN [content].[Posts] AS [Parent] ON [Parent].[PostId] = [Child].[ParentPostId]
	WHERE [Child].[PostId] > 102 AND
		([Child].[CreatedUtc] <= [Parent].[CreatedUtc]
		OR [Child].[CreatedUtc] > DATEADD(MINUTE, 2880, [Parent].[CreatedUtc])
		OR [Child].[UpdatedUtc] IS NOT NULL OR [Child].[IsDeleted] <> 0
		OR [Child].[LeftRightScore] NOT BETWEEN -1 AND 1
		OR [Child].[Side] NOT IN (-1, 0, 1)
		OR LEFT([Child].[Body], 7) COLLATE Latin1_General_100_BIN2 <> N'Reply: '
		OR DATALENGTH([Child].[Body]) / 2 NOT BETWEEN 7 AND 1000)
)
	THROW 51010, 'Generated row values were invalid.', 1;

SELECT * INTO #Snapshot FROM [content].[Posts];
EXEC [content].[CreatePostTree] @Seed = -42, @MaxChildren = 4, @MaxDepth = 3;
IF EXISTS (SELECT * FROM #Snapshot EXCEPT SELECT * FROM [content].[Posts])
	OR EXISTS (SELECT * FROM [content].[Posts] EXCEPT SELECT * FROM #Snapshot)
	THROW 51012, 'Repeat call changed posts.', 1;

UPDATE [content].[Posts] SET [IsDeleted] = 1 WHERE [ParentPostId] IS NULL;
SET IDENTITY_INSERT [content].[Posts] ON;
INSERT INTO [content].[Posts] ([PostId], [UserId], [ParentPostId], [Body], [CreatedUtc], [IsDeleted])
VALUES (1000001, '00000000-0000-0000-0000-000000000001', NULL, N'Existing tree root', '2026-01-01T00:00:00', 0),
	   (1000002, '00000000-0000-0000-0000-000000000001', 1000001, N'Existing tree child', '2026-01-01T01:00:00', 0);
SET IDENTITY_INSERT [content].[Posts] OFF;
DECLARE @Seed INT = 0;
WHILE CONVERT(BIGINT, 0x00 + SUBSTRING(HASHBYTES('SHA2_256',
	CONVERT(BINARY(4), @Seed) + CONVERT(BINARY(8), CONVERT(BIGINT, 1000002)) + CONVERT(BINARY(4), 0)
	+ CONVERT(BINARY(4), 1) + CONVERT(BINARY(4), 0)), 1, 7)) % 5 = 0
	SET @Seed += 1;
EXEC [content].[CreatePostTree] @Seed = @Seed, @MaxChildren = 4, @MaxDepth = 2;
IF NOT EXISTS (SELECT 1 FROM [content].[Posts] WHERE [ParentPostId] = 1000002)
	THROW 51013, 'A level with no inserts did not traverse existing children.', 1;
IF (SELECT COUNT(*) FROM [content].[Posts] WHERE [ParentPostId] = 1000001) <> 1
	THROW 51014, 'Existing parent received additional children.', 1;

UPDATE [content].[Posts] SET [IsDeleted] = 1 WHERE [ParentPostId] IS NULL;
SET IDENTITY_INSERT [content].[Posts] ON;
INSERT INTO [content].[Posts] ([PostId], [UserId], [ParentPostId], [Body], [CreatedUtc], [IsDeleted])
VALUES (2000001, '00000000-0000-0000-0000-000000000001', NULL, N'Overflow root', '9999-12-31T23:59:59.9999999', 0);
SET IDENTITY_INSERT [content].[Posts] OFF;
SET @Seed = 0;
WHILE CONVERT(BIGINT, 0x00 + SUBSTRING(HASHBYTES('SHA2_256',
	CONVERT(BINARY(4), @Seed) + CONVERT(BINARY(8), CONVERT(BIGINT, 2000001)) + CONVERT(BINARY(4), 0)
	+ CONVERT(BINARY(4), 1) + CONVERT(BINARY(4), 0)), 1, 7)) % 5 = 0
	SET @Seed += 1;
SET @Before = (SELECT COUNT_BIG(*) FROM [content].[Posts]);
SET @Caught = 0;
BEGIN TRY
	EXEC [content].[CreatePostTree] @Seed = @Seed, @MaxChildren = 4, @MaxDepth = 1;
END TRY
BEGIN CATCH
	IF ERROR_NUMBER() NOT IN (517, 8115) THROW;
	SET @Caught = 1;
END CATCH;
DECLARE @After BIGINT = (SELECT COUNT_BIG(*) FROM [content].[Posts]);
DECLARE @TransactionState INT = XACT_STATE();
IF @Caught = 0 OR @TransactionState <> 0 OR @After <> @Before
	THROW 51015, 'Timestamp overflow did not roll back.', 1;
PRINT 'Per-database checks passed.';
