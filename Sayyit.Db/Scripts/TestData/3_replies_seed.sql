-- Separate batch so these variables cannot collide with earlier post-deployment scripts.
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;

PRINT N'3_replies_seed.sql reached; DeploymentEnvironment=$(DeploymentEnvironment)';
IF N'$(DeploymentEnvironment)' <> N'dev' AND N'$(DeploymentEnvironment)' <> N'prod'
	PRINT N'Skipping test-reply generation outside dev and prod.';
ELSE IF NOT EXISTS (SELECT 1 FROM [auth].[Users])
	PRINT N'Skipping test-reply generation because no users exist.';
ELSE
BEGIN
	-- Builds deterministic reply trees below the posts created by 2_top_level_seed.sql.
	EXEC [content].[CreatePostTree] @Seed = 1234, @MaxChildren = 3, @MaxDepth = 3;

	-- Replays the replies in creation order, applying the scoring done by the API's ReplyService.CreateAsync.
	-- These must match the API "Scoring" settings.
	DECLARE @K FLOAT = 0.1;
	DECLARE @Lambda FLOAT = 0.1;
	DECLARE @Alpha FLOAT = 0.2;

	DECLARE @ReplyId BIGINT, @ParentId BIGINT, @ReplierId UNIQUEIDENTIFIER, @Side SMALLINT,
		@CreatedUtc DATETIME2(7), @ReplierScore DECIMAL(5,4), @ParentAuthorId UNIQUEIDENTIFIER,
		@ParentSide SMALLINT, @OldParentScore DECIMAL(5,4), @NewParentScore DECIMAL(5,4),
		@ResponseSum FLOAT, @Input FLOAT;

	-- Replies not yet replayed, which therefore must not count towards a user's score.
	CREATE TABLE #PendingReplies ([PostId] BIGINT NOT NULL PRIMARY KEY);

	BEGIN TRY
		BEGIN TRANSACTION;

		DECLARE @LockResult INT;
		EXEC @LockResult = sys.sp_getapplock @Resource = N'Sayyit.PostScoring', @LockMode = 'Exclusive',
			@LockOwner = 'Transaction', @LockTimeout = 15000;
		IF @LockResult < 0
			THROW 51020, 'Unable to acquire scoring lock.', 1;

		INSERT INTO #PendingReplies ([PostId])
		SELECT [PostId] FROM [content].[Posts] WHERE [ParentPostId] IS NOT NULL;

		-- Vote totals may be left over from votes removed by 1_delete.sql.
		UPDATE [User]
		SET [VoteEvidenceSum] = [Votes].[Evidence], [VoteCount] = [Votes].[VoteCount]
		FROM [auth].[Users] AS [User]
		CROSS APPLY
		(
			SELECT COUNT(*) AS [VoteCount], COALESCE(SUM([Evidence]), 0) AS [Evidence]
			FROM [content].[PostVotes]
			WHERE [UserId] = [User].[UserId]
		) AS [Votes];

		DECLARE [Replies] CURSOR LOCAL STATIC FORWARD_ONLY FOR
			SELECT [PostId], [ParentPostId], [UserId], [Side], [CreatedUtc]
			FROM [content].[Posts]
			WHERE [ParentPostId] IS NOT NULL
			ORDER BY [CreatedUtc], [PostId];

		OPEN [Replies];
		WHILE 1 = 1
		BEGIN
			FETCH NEXT FROM [Replies] INTO @ReplyId, @ParentId, @ReplierId, @Side, @CreatedUtc;
			IF @@FETCH_STATUS <> 0 BREAK;

			SELECT @ReplierScore = [LeftRightScore] FROM [auth].[Users] WHERE [UserId] = @ReplierId;

			-- tanh(K * side), using a negative exponent.
			SET @Input = @K * @Side;
			UPDATE [content].[Posts]
			SET [ReplierSide] = CASE WHEN @ReplierScore < -0.1 THEN -1 WHEN @ReplierScore > 0.1 THEN 1 ELSE 0 END,
				[ReplyResponse] = NULLIF(@Side, 0),
				[LeftRightScore] = ROUND(CONVERT(DECIMAL(19,12),
					SIGN(@Input) * (1 - EXP(-2 * ABS(@Input))) / (1 + EXP(-2 * ABS(@Input)))), 4)
			WHERE [PostId] = @ReplyId;

			DELETE FROM #PendingReplies WHERE [PostId] = @ReplyId;

			SELECT @ParentAuthorId = [UserId], @ParentSide = [Side], @OldParentScore = [LeftRightScore]
			FROM [content].[Posts]
			WHERE [PostId] = @ParentId;

			SET @NewParentScore = @OldParentScore;

			-- Middle replies do not change the parent's score.
			IF @Side <> 0
			BEGIN
				SET @ResponseSum =
					(SELECT COALESCE(SUM(CONVERT(FLOAT, [Response])), 0) FROM [content].[PostVotes] WHERE [PostId] = @ParentId)
					+ (SELECT COALESCE(SUM(CONVERT(FLOAT, [ReplyResponse])), 0) FROM [content].[Posts]
						WHERE [ParentPostId] = @ParentId AND [IsDeleted] = 0 AND [ReplyResponse] IS NOT NULL);
				SET @Input = @K * (@ParentSide + @ResponseSum);
				SET @NewParentScore = ROUND(CONVERT(DECIMAL(19,12),
					SIGN(@Input) * (1 - EXP(-2 * ABS(@Input))) / (1 + EXP(-2 * ABS(@Input)))), 4);

				UPDATE [content].[Posts]
				SET [LeftRightScore] = @NewParentScore, [UpdatedUtc] = @CreatedUtc
				WHERE [PostId] = @ParentId;
			END;

			-- Recalculate the replier, and the parent's author if the parent's score changed.
			UPDATE [User]
			SET [LeftRightScore] = CASE WHEN [Total].[N] = 0 THEN 0 ELSE ROUND(CONVERT(DECIMAL(19,12),
					(1 - EXP(-@Lambda * [Total].[N]))
						* ([Posts].[PostSum] + @Alpha * [User].[VoteEvidenceSum]) / [Total].[N]), 4) END,
				[UpdatedUtc] = SYSUTCDATETIME()
			FROM [auth].[Users] AS [User]
			CROSS APPLY
			(
				SELECT COUNT(*) AS [PostCount], COALESCE(SUM(CONVERT(FLOAT, [Post].[LeftRightScore])), 0) AS [PostSum]
				FROM [content].[Posts] AS [Post]
				WHERE [Post].[UserId] = [User].[UserId] AND [Post].[IsDeleted] = 0
					AND NOT EXISTS (SELECT 1 FROM #PendingReplies AS [Pending] WHERE [Pending].[PostId] = [Post].[PostId])
			) AS [Posts]
			CROSS APPLY (SELECT [Posts].[PostCount] + @Alpha * [User].[VoteCount] AS [N]) AS [Total]
			WHERE [User].[UserId] = @ReplierId
				OR ([User].[UserId] = @ParentAuthorId AND @NewParentScore <> @OldParentScore);
		END;
		CLOSE [Replies];
		DEALLOCATE [Replies];

		COMMIT TRANSACTION;
	END TRY
	BEGIN CATCH
		IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
		THROW;
	END CATCH;

	DROP TABLE #PendingReplies;
END;
GO
