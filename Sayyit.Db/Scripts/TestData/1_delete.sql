SET NOCOUNT ON;
SET XACT_ABORT ON;

IF N'$(DeploymentEnvironment)' = N'dev' OR N'$(DeploymentEnvironment)' = N'prod'
BEGIN
	PRINT N'1_delete.sql reached; DeploymentEnvironment=$(DeploymentEnvironment)';
	BEGIN TRY
		BEGIN TRANSACTION;

		IF OBJECT_ID(N'[auth].[ConfidenceSnapshots]', N'U') IS NOT NULL
			EXEC sys.sp_executesql N'DELETE FROM [auth].[ConfidenceSnapshots];';

		IF OBJECT_ID(N'[auth].[UserActivityDays]', N'U') IS NOT NULL
			EXEC sys.sp_executesql N'DELETE FROM [auth].[UserActivityDays];';

		IF OBJECT_ID(N'[auth].[UserBan]', N'U') IS NOT NULL
			EXEC sys.sp_executesql N'DELETE FROM [auth].[UserBan];';

		IF OBJECT_ID(N'[auth].[UserBlock]', N'U') IS NOT NULL
			EXEC sys.sp_executesql N'DELETE FROM [auth].[UserBlock];';

		IF OBJECT_ID(N'[auth].[UserStatusHistory]', N'U') IS NOT NULL
			EXEC sys.sp_executesql N'DELETE FROM [auth].[UserStatusHistory];';

		IF OBJECT_ID(N'[content].[PostVoteAudit]', N'U') IS NOT NULL
			EXEC sys.sp_executesql N'DELETE FROM [content].[PostVoteAudit];';

		IF OBJECT_ID(N'[content].[PostVotes]', N'U') IS NOT NULL
			EXEC sys.sp_executesql N'DELETE FROM [content].[PostVotes];';

		WHILE 1 = 1
		BEGIN
			DELETE [Post]
			FROM [content].[Posts] AS [Post]
			WHERE NOT EXISTS
			(
				SELECT 1
				FROM [content].[Posts] AS [Child]
				WHERE [Child].[ParentPostId] = [Post].[PostId]
			);

			IF @@ROWCOUNT = 0
				BREAK;
		END;

		DBCC CHECKIDENT (N'[content].[Posts]', RESEED, 0) WITH NO_INFOMSGS;

		COMMIT TRANSACTION;
	END TRY
	BEGIN CATCH
		IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
		THROW;
	END CATCH;
END;
