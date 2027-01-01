CREATE TABLE [content].[PostVoteAudit]
(
	[PostVoteAuditId] BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT [PK_PostVoteAudit] PRIMARY KEY,
	[PostId] BIGINT NOT NULL,
	[UserId] UNIQUEIDENTIFIER NOT NULL,
	[AuthorUserId] UNIQUEIDENTIFIER NOT NULL,
	[OldDirection] SMALLINT NULL,
	[NewDirection] SMALLINT NULL,
	[OldEvidence] DECIMAL(5,4) NULL,
	[NewEvidence] DECIMAL(5,4) NULL,
	[OldResponse] DECIMAL(9,8) NULL,
	[NewResponse] DECIMAL(9,8) NULL,
	[PostSideBefore] SMALLINT NOT NULL,
	[PostScoreBefore] DECIMAL(5,4) NOT NULL,
	[VoterScoreBefore] DECIMAL(5,4) NOT NULL,
	[PostScoreAfter] DECIMAL(5,4) NOT NULL,
	[VoterScoreAfter] DECIMAL(5,4) NOT NULL,
	[AuthorScoreAfter] DECIMAL(5,4) NOT NULL,
	[PostSensitivityK] FLOAT NOT NULL,
	[ConfidenceLambda] FLOAT NOT NULL,
	[VoteInfluenceOnUser] FLOAT NOT NULL,
	[VoteWeight] FLOAT NOT NULL CONSTRAINT [DF_PostVoteAudit_VoteWeight] DEFAULT (0),
	[InitialPostLean] FLOAT NOT NULL,
	[OccurredUtc] DATETIME2(7) NOT NULL,
	CONSTRAINT [FK_PostVoteAudit_Posts] FOREIGN KEY ([PostId]) REFERENCES [content].[Posts] ([PostId]),
	CONSTRAINT [FK_PostVoteAudit_Users] FOREIGN KEY ([UserId]) REFERENCES [auth].[Users] ([UserId]),
	CONSTRAINT [FK_PostVoteAudit_Authors] FOREIGN KEY ([AuthorUserId]) REFERENCES [auth].[Users] ([UserId]),
	CONSTRAINT [CK_PostVoteAudit_OldDirection] CHECK ([OldDirection] IS NULL OR [OldDirection] IN (-1, 1)),
	CONSTRAINT [CK_PostVoteAudit_NewDirection] CHECK ([NewDirection] IS NULL OR [NewDirection] IN (-1, 1))
);
GO
CREATE INDEX [IX_PostVoteAudit_PostId_OccurredUtc] ON [content].[PostVoteAudit] ([PostId], [OccurredUtc]);
