CREATE TABLE [content].[PostVotes]
(
	[PostId] BIGINT NOT NULL,
	[UserId] UNIQUEIDENTIFIER NOT NULL,
	[Direction] SMALLINT NOT NULL,
	[Evidence] DECIMAL(5,4) NOT NULL,
	[Response] DECIMAL(9,8) NOT NULL,
	[CreatedUtc] DATETIME2(7) NOT NULL,
	[UpdatedUtc] DATETIME2(7) NOT NULL,
	CONSTRAINT [PK_PostVotes] PRIMARY KEY ([PostId], [UserId]),
	CONSTRAINT [FK_PostVotes_Posts] FOREIGN KEY ([PostId]) REFERENCES [content].[Posts] ([PostId]),
	CONSTRAINT [FK_PostVotes_Users] FOREIGN KEY ([UserId]) REFERENCES [auth].[Users] ([UserId]),
	CONSTRAINT [CK_PostVotes_Direction] CHECK ([Direction] IN (-1, 1)),
	CONSTRAINT [CK_PostVotes_Evidence] CHECK ([Evidence] BETWEEN -1 AND 1),
	CONSTRAINT [CK_PostVotes_Response] CHECK ([Response] BETWEEN -1 AND 1)
);
GO
CREATE INDEX [IX_PostVotes_UserId] ON [content].[PostVotes] ([UserId]);
