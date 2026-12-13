SET NOCOUNT ON;
SET XACT_ABORT ON;

IF NOT EXISTS (SELECT 1 FROM [auth].[Users])
    PRINT N'Skipping test-post generation because no users exist.';
ELSE
BEGIN
    DECLARE @Alphabet NVARCHAR(100) = N'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,!?';
    DECLARE @AlphabetLength INT = LEN(@Alphabet);
    DECLARE @UserCount INT = (SELECT COUNT(*) FROM [auth].[Users]);
    DECLARE @BaseUtc DATETIME2(7) = '2026-01-01T00:00:00';
    DECLARE @State BIGINT = 12345;
    DECLARE @PostNumber INT = 1;
    DECLARE @UserOffset INT;
    DECLARE @BodyLength INT;
    DECLARE @Position INT;
    DECLARE @CharacterIndex INT;
    DECLARE @Body NVARCHAR(1000);
    DECLARE @UserScore DECIMAL(5,4);
    DECLARE @PostLeftRightScore DECIMAL(5,4);
    DECLARE @BasePostSide SMALLINT;
    DECLARE @PostSide SMALLINT;
    DECLARE @UserId UNIQUEIDENTIFIER;

    BEGIN TRY
        BEGIN TRANSACTION;

        DELETE FROM [content].[Posts];

        SET IDENTITY_INSERT [content].[Posts] ON;

        WHILE @PostNumber <= 100
        BEGIN
            SET @State = (@State * 1103515245 + 12345) % 2147483648;
            SET @UserOffset = CONVERT(INT, (@State / 65536) % @UserCount);

            SELECT @UserId = [UserId], @UserScore = [LeftRightScore]
            FROM [auth].[Users]
            ORDER BY [UserId]
            OFFSET @UserOffset ROWS FETCH NEXT 1 ROWS ONLY;

            SET @PostLeftRightScore = @UserScore * 0.1;
            SET @BasePostSide = CASE WHEN @UserScore < 0 THEN -1 WHEN @UserScore > 0 THEN 1 ELSE 0 END;

            SET @State = (@State * 1103515245 + 12345) % 2147483648;
            SET @PostSide = CASE WHEN (@State / 65536) % 100 < 10 THEN -@BasePostSide ELSE @BasePostSide END;

            SET @State = (@State * 1103515245 + 12345) % 2147483648;
            SET @BodyLength = 1 + CONVERT(INT, (@State / 65536) % 1000);

            SET @Body = N'';
            SET @Position = 1;
            WHILE @Position <= @BodyLength
            BEGIN
                SET @State = (@State * 1103515245 + 12345) % 2147483648;
                SET @CharacterIndex = 1 + CONVERT(INT, (@State / 65536) % @AlphabetLength);
                SET @Body = @Body + SUBSTRING(@Alphabet, @CharacterIndex, 1);
                SET @Position += 1;
            END;

            INSERT INTO [content].[Posts]
                ([PostId], [UserId], [Body], [LeftRightScore], [Side], [CreatedUtc], [UpdatedUtc], [IsDeleted])
            VALUES
                (@PostNumber, @UserId, @Body, @PostLeftRightScore, @PostSide,
                 DATEADD(MINUTE, @PostNumber, @BaseUtc), NULL, 0);

            SET @PostNumber += 1;
        END;

        SET IDENTITY_INSERT [content].[Posts] OFF;
        DBCC CHECKIDENT (N'[content].[Posts]', RESEED, 100) WITH NO_INFOMSGS;

        COMMIT TRANSACTION;

        SELECT COUNT(*) AS [PostsCreated] FROM [content].[Posts];
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;