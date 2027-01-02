
/*
Creates deterministic replies below existing, non-deleted top-level posts.

EXEC [content].[CreatePostTree] @Seed = 42, @MaxChildren = 4, @MaxDepth = 3;

Children and depth are limited to 10 and 5 respectively. The maximum number
of new posts per root is SUM(@MaxChildren^k), where k = 1..@MaxDepth
(at most 111,110). The procedure requires that no existing replies exist, including
deleted replies. Deleted top-level posts are skipped.

Scores range from -1.0000 to 1.0000. Side is independently selected from
-1, 0, and 1. Bodies use the top-level seed alphabet and are 7..1000
characters long, including the reply prefix.

Hash input is the concatenation of SQL Server's fixed-width binary conversions
of Seed (4 bytes), ParentPostId (8), SlotNumber (4), Purpose (4), and Position
(4). Purpose codes are 1=count, 2=user, 3=score, 4=side, 5=body length,
6=body character, and 7=time. Position is zero except for body characters.
The first seven SHA-256 bytes are prefixed with 0x00 and converted to bigint.

Reproduction requires identical starting posts, users, identity allocation
state, procedure version, and parameters, without concurrent writes or
identity allocation. Different database collations do not affect the hashes.
An exclusive Posts table lock is held for the run; large trees can consume
substantial transaction log space and block other work. Call without an
existing transaction.
*/
CREATE OR ALTER PROCEDURE [Content].[CreatePostTree]
	@Seed INT = 1234,
	@MaxChildren INT = 3,
	@MaxDepth INT = 3
AS
BEGIN
	SET NOCOUNT ON;

	IF @@TRANCOUNT <> 0
		THROW 50000, 'CreatePostTree must be called without an existing transaction.', 1;

	SET XACT_ABORT ON;

	IF @Seed IS NULL
		THROW 50001, '@Seed is required and cannot be NULL.', 1;
	IF @MaxChildren IS NULL OR @MaxChildren < 0 OR @MaxChildren > 10
		THROW 50002, '@MaxChildren must be between 0 and 10.', 1;
	IF @MaxDepth IS NULL OR @MaxDepth < 0 OR @MaxDepth > 5
		THROW 50003, '@MaxDepth must be between 0 and 5.', 1;

	DECLARE @Alphabet NVARCHAR(100) = N'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,!?';
	DECLARE @AlphabetLength INT = LEN(@Alphabet);
	DECLARE @Level INT = 1;
	DECLARE @Inserted BIGINT = 0;
	DECLARE @UserCount BIGINT;

	CREATE TABLE #Users
	(
		[RowNumber] BIGINT NOT NULL PRIMARY KEY,
		[UserId] UNIQUEIDENTIFIER NOT NULL
	);
	CREATE TABLE #Parents
	(
		[PostId] BIGINT NOT NULL PRIMARY KEY,
		[CreatedUtc] DATETIME2(7) NOT NULL
	);
	CREATE TABLE #NextParents
	(
		[PostId] BIGINT NOT NULL PRIMARY KEY,
		[CreatedUtc] DATETIME2(7) NOT NULL
	);
	CREATE TABLE #Numbers
	(
		[Number] INT NOT NULL PRIMARY KEY
	);
	CREATE TABLE #Slots
	(
		[ParentPostId] BIGINT NOT NULL,
		[ParentCreatedUtc] DATETIME2(7) NOT NULL,
		[SlotNumber] INT NOT NULL,
		[HashPrefix] BINARY(16) NOT NULL,
		PRIMARY KEY ([ParentPostId], [SlotNumber])
	);

	INSERT INTO #Numbers ([Number])
	SELECT 1 + [A].[Digit] + 10 * [B].[Digit] + 100 * [C].[Digit]
	FROM (VALUES (0), (1), (2), (3), (4), (5), (6), (7), (8), (9)) AS [A] ([Digit])
	CROSS JOIN (VALUES (0), (1), (2), (3), (4), (5), (6), (7), (8), (9)) AS [B] ([Digit])
	CROSS JOIN (VALUES (0), (1), (2), (3), (4), (5), (6), (7), (8), (9)) AS [C] ([Digit]);

	BEGIN TRY
		BEGIN TRANSACTION;

		INSERT INTO #Parents ([PostId], [CreatedUtc])
		SELECT [PostId], [CreatedUtc]
		FROM [content].[Posts] WITH (TABLOCKX, HOLDLOCK)
		WHERE [ParentPostId] IS NULL AND [IsDeleted] = 0;

		IF EXISTS (SELECT 1 FROM [content].[Posts] WHERE [ParentPostId] IS NOT NULL)
			THROW 50004, 'CreatePostTree can not run with existing replies.', 1;

		INSERT INTO #Users ([RowNumber], [UserId])
		SELECT ROW_NUMBER() OVER (ORDER BY [UserId]), [UserId]
		FROM [auth].[Users] WITH (HOLDLOCK);

		SELECT @UserCount = COUNT_BIG(*) FROM #Users;
		IF @UserCount = 0
			THROW 50004, 'CreatePostTree requires at least one user in auth.Users.', 1;

		WHILE @Level <= @MaxDepth AND EXISTS (SELECT 1 FROM #Parents)
		BEGIN
			TRUNCATE TABLE #Slots;

			INSERT INTO #Slots ([ParentPostId], [ParentCreatedUtc], [SlotNumber], [HashPrefix])
			SELECT [Parent].[PostId], [Parent].[CreatedUtc], [Number].[Number],
				CONVERT(BINARY(4), @Seed) + CONVERT(BINARY(8), [Parent].[PostId])
					+ CONVERT(BINARY(4), [Number].[Number])
			FROM #Parents AS [Parent]
			CROSS APPLY
			(
				SELECT CONVERT(BIGINT, 0x00 + SUBSTRING(HASHBYTES('SHA2_256',
					CONVERT(BINARY(4), @Seed) + CONVERT(BINARY(8), [Parent].[PostId])
					+ CONVERT(BINARY(4), 0) + CONVERT(BINARY(4), 1) + CONVERT(BINARY(4), 0)), 1, 7)) AS [Value]
			) AS [CountHash]
			INNER JOIN #Numbers AS [Number]
				ON [Number].[Number] <= [CountHash].[Value] % (@MaxChildren + 1)
			WHERE NOT EXISTS
			(
				SELECT 1 FROM [content].[Posts] AS [Child]
				WHERE [Child].[ParentPostId] = [Parent].[PostId]
			);

			INSERT INTO [content].[Posts]
				([UserId], [ParentPostId], [Body], [LeftRightScore], [Side], [CreatedUtc], [UpdatedUtc], [IsDeleted])
			SELECT [User].[UserId], [Slot].[ParentPostId], [Body].[Value],
				CONVERT(DECIMAL(5,4), (CONVERT(INT, [Hashes].[ScoreHash] % 20001) - 10000) / CONVERT(DECIMAL(10,4), 10000)),
				CONVERT(SMALLINT, [Hashes].[SideHash] % 3 - 1),
				DATEADD(MINUTE, 1 + CONVERT(INT, [Hashes].[TimeHash] % 2880), [Slot].[ParentCreatedUtc]),
				NULL, 0
			FROM #Slots AS [Slot]
			CROSS APPLY
			(
				SELECT
					CONVERT(BIGINT, 0x00 + SUBSTRING(HASHBYTES('SHA2_256', [Slot].[HashPrefix] + CONVERT(BINARY(4), 2) + CONVERT(BINARY(4), 0)), 1, 7)) AS [UserHash],
					CONVERT(BIGINT, 0x00 + SUBSTRING(HASHBYTES('SHA2_256', [Slot].[HashPrefix] + CONVERT(BINARY(4), 3) + CONVERT(BINARY(4), 0)), 1, 7)) AS [ScoreHash],
					CONVERT(BIGINT, 0x00 + SUBSTRING(HASHBYTES('SHA2_256', [Slot].[HashPrefix] + CONVERT(BINARY(4), 4) + CONVERT(BINARY(4), 0)), 1, 7)) AS [SideHash],
					CONVERT(BIGINT, 0x00 + SUBSTRING(HASHBYTES('SHA2_256', [Slot].[HashPrefix] + CONVERT(BINARY(4), 5) + CONVERT(BINARY(4), 0)), 1, 7)) AS [LengthHash],
					CONVERT(BIGINT, 0x00 + SUBSTRING(HASHBYTES('SHA2_256', [Slot].[HashPrefix] + CONVERT(BINARY(4), 7) + CONVERT(BINARY(4), 0)), 1, 7)) AS [TimeHash]
			) AS [Hashes]
			INNER JOIN #Users AS [User] ON [User].[RowNumber] = [Hashes].[UserHash] % @UserCount + 1
			CROSS APPLY
			(
				SELECT N'Reply: ' + ISNULL(
					STRING_AGG(CONVERT(NVARCHAR(MAX), [Characters].[Character]), N'')
						WITHIN GROUP (ORDER BY [Characters].[Number]), N'') AS [Value]
				FROM
				(
					SELECT [Number].[Number], SUBSTRING(@Alphabet COLLATE Latin1_General_100_BIN2,
						1 + CONVERT(INT, CONVERT(BIGINT, 0x00 + SUBSTRING(HASHBYTES('SHA2_256',
							[Slot].[HashPrefix] + CONVERT(BINARY(4), 6) + CONVERT(BINARY(4), [Number].[Number])), 1, 7)) % @AlphabetLength), 1) AS [Character]
					FROM #Numbers AS [Number]
					WHERE [Number].[Number] <= [Hashes].[LengthHash] % 994
				) AS [Characters]
			) AS [Body]
			ORDER BY [Slot].[ParentPostId], [Slot].[SlotNumber];

			SET @Inserted += @@ROWCOUNT;

			TRUNCATE TABLE #NextParents;
			INSERT INTO #NextParents ([PostId], [CreatedUtc])
			SELECT [Child].[PostId], [Child].[CreatedUtc]
			FROM [content].[Posts] AS [Child]
			INNER JOIN #Parents AS [Parent] ON [Child].[ParentPostId] = [Parent].[PostId]
			WHERE [Child].[IsDeleted] = 0;

			TRUNCATE TABLE #Parents;
			INSERT INTO #Parents ([PostId], [CreatedUtc])
			SELECT [PostId], [CreatedUtc] FROM #NextParents;

			SET @Level += 1;
		END;

		COMMIT TRANSACTION;
	END TRY
	BEGIN CATCH
		IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
		THROW;
	END CATCH;

	SELECT @Inserted AS [PostsInserted];
END;