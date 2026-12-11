/*
Post-Deployment Script 1: Content.Posts							
--------------------------------------------------------------------------------------
 Script to add test data to content.Posts table, requires existing users.
 It generates 100 posts with random content from existing users in the auth.Users table.	
			
--------------------------------------------------------------------------------------
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF NOT EXISTS (SELECT 1 FROM [auth].[Users])
BEGIN
    PRINT N'Skipping test-post generation because no users exist.';
    RETURN;
END

DECLARE @Alphabet NVARCHAR(100) =
    N'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,!?';

DECLARE @AlphabetLength INT = LEN(@Alphabet);
DECLARE @PostNumber INT = 0;
DECLARE @BodyLength INT;
DECLARE @CharacterIndex INT;
DECLARE @Body NVARCHAR(1000);
DECLARE @PostLeftRightScore INT;
DECLARE @UserId UNIQUEIDENTIFIER;

BEGIN TRY
    BEGIN TRANSACTION;

    WHILE @PostNumber < 100
    BEGIN
        -- Select an existing user to satisfy FK_Posts_Users.
        SELECT TOP (1)
            @UserId = [UserId],
            @PostLeftRightScore = [LeftRightScore] * 0.1
        FROM [auth].[Users]
        ORDER BY NEWID();

        -- Convert to BIGINT before ABS to avoid INT overflow.
        SET @BodyLength =
            1 + CONVERT(INT, ABS(CONVERT(BIGINT, CHECKSUM(NEWID()))) % 1000);

        SET @Body = N'';

        WHILE DATALENGTH(@Body) / 2 < @BodyLength
        BEGIN
            SET @CharacterIndex =
                1 + CONVERT(
                    INT,
                    ABS(CONVERT(BIGINT, CHECKSUM(NEWID()))) % @AlphabetLength
                );

            SET @Body = @Body + SUBSTRING(@Alphabet, @CharacterIndex, 1);
            SET @PostLeftRightScore = @PostLeftRightScore * 0.1;
        END;

        INSERT INTO [content].[Posts] ([UserId], [Body], [LeftRightScore])
        VALUES (@UserId, @Body, @PostLeftRightScore);

        SET @PostNumber += 1;
    END;

    COMMIT TRANSACTION;

    SELECT @PostNumber AS [PostsCreated];
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;