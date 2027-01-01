/*
Development only: deletes every reply (content.Posts with a ParentPostId) and removes the effect replies had on
top-level posts, votes and vote audit history. No top-level post is deleted.

Vote history is replayed from content.PostVoteAudit (using the settings stored on each row) as if no reply had existed.
Replay uses the current additive post-scoring formula for all events, including events created under older formulas.
auth.Users scores and vote totals are derived from that data, so affected users are updated too.
Posts and users that replies never influenced keep their current values.
auth.ConfidenceSnapshots is historical and is not changed.

This rewrites audit history. Never run it against data that must be retained.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
CREATE OR ALTER PROCEDURE #ReplayUserScore
	@UserId UNIQUEIDENTIFIER,
	@AsOfUtc DATETIME2(7),
	@Lambda FLOAT,
	@Alpha FLOAT,
	@Score DECIMAL(5,4) OUTPUT
AS
BEGIN
	DECLARE @PostSum FLOAT, @PostCount INT, @Evidence FLOAT, @VoteCount INT;

	SELECT @PostSum = COALESCE(SUM(CONVERT(FLOAT, [Score])), 0), @PostCount = COUNT(*)
	FROM #Post
	WHERE [UserId] = @UserId AND [IsDeleted] = 0 AND [CreatedUtc] <= @AsOfUtc;

	SELECT @Evidence = COALESCE(SUM(CONVERT(FLOAT, [Evidence])), 0), @VoteCount = COUNT(*)
	FROM #Vote
	WHERE [UserId] = @UserId;

	DECLARE @Count FLOAT = @PostCount + @Alpha * @VoteCount;

	SET @Score = CASE WHEN @Count = 0 THEN 0 ELSE ROUND(CONVERT(DECIMAL(19,12),
		(1 - EXP(-@Lambda * @Count)) * (@PostSum + @Alpha * @Evidence) / @Count), 4) END;
END;
GO
--IF LOWER(DB_NAME()) LIKE N'%prod%'
--	THROW 51010, 'delete_replies.sql must not be run against a production database.', 1;

-- Must match the API "Scoring" settings.
DECLARE @K FLOAT = 0.1;
DECLARE @Lambda FLOAT = 0.1;
DECLARE @Alpha FLOAT = 0.2;

DROP TABLE IF EXISTS #Post, #Vote, #AffectedPost, #AffectedUser;

BEGIN TRY
	BEGIN TRANSACTION;

	DECLARE @LockResult INT;
	EXEC @LockResult = sys.sp_getapplock @Resource = N'Sayyit.PostScoring', @LockMode = 'Exclusive',
		@LockOwner = 'Transaction', @LockTimeout = 15000;
	IF @LockResult < 0
		THROW 51011, 'Unable to acquire scoring lock.', 1;

	-- Top-level posts whose score included a Left/Right reply.
	SELECT DISTINCT [Parent].[PostId]
	INTO #AffectedPost
	FROM [content].[Posts] AS [Parent]
	INNER JOIN [content].[Posts] AS [Reply] ON [Reply].[ParentPostId] = [Parent].[PostId]
	WHERE [Parent].[ParentPostId] IS NULL AND [Reply].[ReplyResponse] IS NOT NULL;

	CREATE TABLE #Post
	(
		[PostId] BIGINT NOT NULL PRIMARY KEY,
		[UserId] UNIQUEIDENTIFIER NOT NULL,
		[Side] SMALLINT NOT NULL,
		[CreatedUtc] DATETIME2(7) NOT NULL,
		[IsDeleted] BIT NOT NULL,
		[Score] DECIMAL(5,4) NOT NULL
	);

	INSERT INTO #Post ([PostId], [UserId], [Side], [CreatedUtc], [IsDeleted], [Score])
	SELECT [Post].[PostId], [Post].[UserId], [Post].[Side], [Post].[CreatedUtc], [Post].[IsDeleted],
		CASE WHEN [Post].[PostId] IN (SELECT [PostId] FROM #AffectedPost)
			THEN ROUND(CONVERT(DECIMAL(19,12), [Post].[Side] * (1 - EXP(-2 * @K)) / (1 + EXP(-2 * @K))), 4)
			ELSE COALESCE([First].[PostScoreBefore], [Post].[LeftRightScore]) END
	FROM [content].[Posts] AS [Post]
	OUTER APPLY
	(
		SELECT TOP (1) [PostScoreBefore]
		FROM [content].[PostVoteAudit]
		WHERE [PostId] = [Post].[PostId]
		ORDER BY [OccurredUtc], [PostVoteAuditId]
	) AS [First]
	WHERE [Post].[ParentPostId] IS NULL;

	-- Reply authors, authors of affected posts, and anyone who voted on a reply.
	SELECT [UserId]
	INTO #AffectedUser
	FROM [content].[Posts]
	WHERE [ParentPostId] IS NOT NULL
	UNION
	SELECT [UserId] FROM #Post WHERE [PostId] IN (SELECT [PostId] FROM #AffectedPost)
	UNION
	SELECT [Vote].[UserId]
	FROM [content].[PostVotes] AS [Vote]
	INNER JOIN [content].[Posts] AS [Post] ON [Post].[PostId] = [Vote].[PostId]
	WHERE [Post].[ParentPostId] IS NOT NULL
	UNION
	SELECT [Audit].[UserId]
	FROM [content].[PostVoteAudit] AS [Audit]
	INNER JOIN [content].[Posts] AS [Post] ON [Post].[PostId] = [Audit].[PostId]
	WHERE [Post].[ParentPostId] IS NOT NULL;

	-- Changes spread through votes: affected voters change posts, and affected posts change voters and authors.
	DECLARE @Added INT = 1;
	WHILE @Added > 0
	BEGIN
		INSERT INTO #AffectedPost ([PostId])
		SELECT DISTINCT [Audit].[PostId]
		FROM [content].[PostVoteAudit] AS [Audit]
		INNER JOIN #Post AS [Post] ON [Post].[PostId] = [Audit].[PostId]
		WHERE [Audit].[UserId] IN (SELECT [UserId] FROM #AffectedUser)
			AND [Audit].[PostId] NOT IN (SELECT [PostId] FROM #AffectedPost);
		SET @Added = @@ROWCOUNT;

		INSERT INTO #AffectedUser ([UserId])
		SELECT [Audit].[UserId]
		FROM [content].[PostVoteAudit] AS [Audit]
		WHERE [Audit].[PostId] IN (SELECT [PostId] FROM #AffectedPost)
		UNION
		SELECT [UserId] FROM #Post WHERE [PostId] IN (SELECT [PostId] FROM #AffectedPost)
		EXCEPT
		SELECT [UserId] FROM #AffectedUser;
		SET @Added += @@ROWCOUNT;
	END;

	DELETE [Audit]
	FROM [content].[PostVoteAudit] AS [Audit]
	INNER JOIN [content].[Posts] AS [Post] ON [Post].[PostId] = [Audit].[PostId]
	WHERE [Post].[ParentPostId] IS NOT NULL;

	DELETE [Vote]
	FROM [content].[PostVotes] AS [Vote]
	INNER JOIN [content].[Posts] AS [Post] ON [Post].[PostId] = [Vote].[PostId]
	WHERE [Post].[ParentPostId] IS NOT NULL;

	DELETE FROM [content].[Posts] WHERE [ParentPostId] IS NOT NULL;
	PRINT CONCAT(N'Replies deleted: ', @@ROWCOUNT);

	CREATE TABLE #Vote
	(
		[PostId] BIGINT NOT NULL,
		[UserId] UNIQUEIDENTIFIER NOT NULL,
		[Direction] SMALLINT NOT NULL,
		[Evidence] DECIMAL(5,4) NOT NULL,
		[Response] DECIMAL(9,8) NOT NULL,
		PRIMARY KEY ([PostId], [UserId])
	);

	DECLARE @AuditId BIGINT, @PostId BIGINT, @VoterId UNIQUEIDENTIFIER, @AuthorId UNIQUEIDENTIFIER,
		@Direction SMALLINT, @Side SMALLINT, @OccurredUtc DATETIME2(7),
		@RowK FLOAT, @RowLambda FLOAT, @RowAlpha FLOAT, @Beta FLOAT, @Neutral FLOAT,
		@VoterBefore DECIMAL(5,4), @VoterAfter DECIMAL(5,4), @AuthorAfter DECIMAL(5,4),
		@ScoreBefore DECIMAL(5,4), @ScoreAfter DECIMAL(5,4),
		@OldDirection SMALLINT, @OldEvidence DECIMAL(5,4), @OldResponse DECIMAL(9,8),
		@NewEvidence DECIMAL(5,4), @NewResponse DECIMAL(9,8),
		@Effective FLOAT, @ResponseSum FLOAT, @Input FLOAT;

	DECLARE [History] CURSOR LOCAL STATIC FORWARD_ONLY FOR
		SELECT [PostVoteAuditId], [PostId], [UserId], [AuthorUserId], [NewDirection], [PostSideBefore], [OccurredUtc],
			[PostSensitivityK], [ConfidenceLambda], [VoteInfluenceOnUser], [VoteConfidenceWeight],
			[NeutralVoterConfidence], [VoterScoreBefore]
		FROM [content].[PostVoteAudit]
		ORDER BY [OccurredUtc], [PostVoteAuditId];

	OPEN [History];
	WHILE 1 = 1
	BEGIN
		FETCH NEXT FROM [History] INTO @AuditId, @PostId, @VoterId, @AuthorId, @Direction, @Side, @OccurredUtc,
			@RowK, @RowLambda, @RowAlpha, @Beta, @Neutral, @VoterBefore;
		IF @@FETCH_STATUS <> 0 BREAK;

		IF @VoterId IN (SELECT [UserId] FROM #AffectedUser)
			EXEC #ReplayUserScore @VoterId, @OccurredUtc, @RowLambda, @RowAlpha, @VoterBefore OUTPUT;

		SELECT @ScoreBefore = [Score] FROM #Post WHERE [PostId] = @PostId;

		SELECT @OldDirection = NULL, @OldEvidence = NULL, @OldResponse = NULL, @NewEvidence = NULL, @NewResponse = NULL;
		SELECT @OldDirection = [Direction], @OldEvidence = [Evidence], @OldResponse = [Response]
		FROM #Vote
		WHERE [PostId] = @PostId AND [UserId] = @VoterId;

		DELETE FROM #Vote WHERE [PostId] = @PostId AND [UserId] = @VoterId;

		IF @Direction IS NOT NULL
		BEGIN
			SET @Effective = CASE WHEN @VoterBefore = 0 THEN @Side * @Neutral ELSE @VoterBefore END;
			SET @NewEvidence = @Direction * @ScoreBefore;
			SET @NewResponse = ROUND(CONVERT(DECIMAL(19,12),
				@Direction * SIGN(@Effective) * (1 - @Beta + @Beta * ABS(@Effective))), 8);

			INSERT INTO #Vote ([PostId], [UserId], [Direction], [Evidence], [Response])
			VALUES (@PostId, @VoterId, @Direction, @NewEvidence, @NewResponse);
		END;

		SELECT @ResponseSum = COALESCE(SUM(CONVERT(FLOAT, [Response])), 0)
		FROM #Vote
		WHERE [PostId] = @PostId;

		-- Use negative exponents to avoid overflow when calculating tanh.
		SET @Input = @RowK * (@Side + @ResponseSum);
		SET @ScoreAfter = ROUND(CONVERT(DECIMAL(19,12),
			SIGN(@Input) * (1 - EXP(-2 * ABS(@Input))) / (1 + EXP(-2 * ABS(@Input)))), 4);

		UPDATE #Post SET [Score] = @ScoreAfter WHERE [PostId] = @PostId;

		EXEC #ReplayUserScore @VoterId, @OccurredUtc, @RowLambda, @RowAlpha, @VoterAfter OUTPUT;
		EXEC #ReplayUserScore @AuthorId, @OccurredUtc, @RowLambda, @RowAlpha, @AuthorAfter OUTPUT;

		IF @PostId IN (SELECT [PostId] FROM #AffectedPost)
		BEGIN
			UPDATE [content].[PostVoteAudit]
			SET [OldDirection] = @OldDirection, [OldEvidence] = @OldEvidence, [OldResponse] = @OldResponse,
				[NewEvidence] = @NewEvidence, [NewResponse] = @NewResponse,
				[PostScoreBefore] = @ScoreBefore, [PostScoreAfter] = @ScoreAfter,
				[VoterScoreBefore] = @VoterBefore, [VoterScoreAfter] = @VoterAfter,
				[AuthorScoreAfter] = @AuthorAfter
			WHERE [PostVoteAuditId] = @AuditId;
		END;
	END;
	CLOSE [History];
	DEALLOCATE [History];

	UPDATE [Target]
	SET [Evidence] = [Replay].[Evidence], [Response] = [Replay].[Response]
	FROM [content].[PostVotes] AS [Target]
	INNER JOIN #Vote AS [Replay] ON [Replay].[PostId] = [Target].[PostId] AND [Replay].[UserId] = [Target].[UserId]
	WHERE [Target].[PostId] IN (SELECT [PostId] FROM #AffectedPost);

	UPDATE [Post]
	SET [LeftRightScore] = ROUND(CONVERT(DECIMAL(19,12),
			SIGN([Input].[Value]) * (1 - EXP(-2 * ABS([Input].[Value]))) / (1 + EXP(-2 * ABS([Input].[Value])))), 4),
		[UpdatedUtc] = (SELECT MAX([OccurredUtc]) FROM [content].[PostVoteAudit] WHERE [PostId] = [Post].[PostId])
	FROM [content].[Posts] AS [Post]
	CROSS APPLY
	(
		SELECT COALESCE(SUM(CONVERT(FLOAT, [Response])), 0) AS [ResponseSum]
		FROM [content].[PostVotes]
		WHERE [PostId] = [Post].[PostId]
	) AS [Votes]
	CROSS APPLY (SELECT @K * ([Post].[Side] + [Votes].[ResponseSum]) AS [Value]) AS [Input]
	WHERE [Post].[PostId] IN (SELECT [PostId] FROM #AffectedPost);

	UPDATE [User]
	SET [VoteEvidenceSum] = [Votes].[Evidence],
		[VoteCount] = [Votes].[VoteCount],
		[LeftRightScore] = CASE WHEN [Total].[N] = 0 THEN 0 ELSE ROUND(CONVERT(DECIMAL(19,12),
			(1 - EXP(-@Lambda * [Total].[N])) * ([Posts].[PostSum] + @Alpha * [Votes].[Evidence]) / [Total].[N]), 4) END,
		[UpdatedUtc] = SYSUTCDATETIME()
	FROM [auth].[Users] AS [User]
	CROSS APPLY
	(
		SELECT COUNT(*) AS [PostCount], COALESCE(SUM(CONVERT(FLOAT, [LeftRightScore])), 0) AS [PostSum]
		FROM [content].[Posts]
		WHERE [UserId] = [User].[UserId] AND [IsDeleted] = 0
	) AS [Posts]
	CROSS APPLY
	(
		SELECT COUNT(*) AS [VoteCount], COALESCE(SUM([Evidence]), 0) AS [Evidence]
		FROM [content].[PostVotes]
		WHERE [UserId] = [User].[UserId]
	) AS [Votes]
	CROSS APPLY (SELECT [Posts].[PostCount] + @Alpha * [Votes].[VoteCount] AS [N]) AS [Total]
	WHERE [User].[UserId] IN (SELECT [UserId] FROM #AffectedUser);

	COMMIT TRANSACTION;
END TRY
BEGIN CATCH
	IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
	THROW;
END CATCH;

DROP TABLE IF EXISTS #Post, #Vote, #AffectedPost, #AffectedUser;
GO
DROP PROCEDURE IF EXISTS #ReplayUserScore;
GO
