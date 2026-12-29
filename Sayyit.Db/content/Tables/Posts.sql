CREATE TABLE [content].[Posts]
(
    [PostId] BIGINT IDENTITY(1, 1) NOT NULL,
    [UserId] UNIQUEIDENTIFIER NOT NULL,
    [ParentPostId] BIGINT NULL,
    [Body] NVARCHAR(MAX) NOT NULL,
    [LeftRightScore] DECIMAL(5,4) NOT NULL CONSTRAINT [DF_Posts_LeftRightScore] DEFAULT (0),
    [Side] SMALLINT NOT NULL CONSTRAINT [DF_Posts_Side] DEFAULT (0),
    [ReplierSide] SMALLINT NULL,
    [ReplyResponse] DECIMAL(9,8) NULL,
    [CreatedUtc] DATETIME2(7) NOT NULL CONSTRAINT [DF_Posts_CreatedUtc] DEFAULT (SYSUTCDATETIME()),
    [UpdatedUtc] DATETIME2(7) NULL,
    [IsDeleted] BIT NOT NULL CONSTRAINT [DF_Posts_IsDeleted] DEFAULT (0),


    CONSTRAINT [PK_Posts]
        PRIMARY KEY CLUSTERED ([PostId]),

    CONSTRAINT [FK_Posts_Users]
        FOREIGN KEY ([UserId])
        REFERENCES [auth].[Users] ([UserId]),

    CONSTRAINT [FK_Posts_ParentPost]
        FOREIGN KEY ([ParentPostId])
        REFERENCES [content].[Posts] ([PostId]),

    CONSTRAINT [CK_Posts_LeftRightScore_Range]
        CHECK ([LeftRightScore] BETWEEN -1 AND 1),

    CONSTRAINT [CK_Posts_Side_Values]
        CHECK ([Side] IN (-1, 0, 1)),

    CONSTRAINT [CK_Posts_ReplierSide_Values]
        CHECK ([ReplierSide] IS NULL OR [ReplierSide] IN (-1, 0, 1)),

    CONSTRAINT [CK_Posts_ReplyResponse_Values]
        CHECK ([ReplyResponse] IS NULL OR [ReplyResponse] IN (-1, 1)),

    CONSTRAINT [CK_Posts_Body_Length]
        CHECK (DATALENGTH([Body]) BETWEEN 1 AND 10000)
);
GO
CREATE INDEX [IX_Posts_DefaultFeed]
    ON [content].[Posts] ([ParentPostId], [CreatedUtc] DESC, [PostId] DESC)
    WHERE [IsDeleted] = 0 AND [ParentPostId] IS NULL;
GO
CREATE INDEX [IX_Posts_ParentPostId]
    ON [content].[Posts] ([ParentPostId])
    INCLUDE ([CreatedUtc], [IsDeleted]);
GO
CREATE INDEX [IX_Posts_FeedReplies]
    ON [content].[Posts] ([ParentPostId], [Side], [CreatedUtc] DESC, [PostId] DESC)
    INCLUDE ([UserId])
    WHERE [IsDeleted] = 0 AND [ParentPostId] IS NOT NULL;
GO
CREATE INDEX [IX_Posts_UserCreatedUtc]
    ON [content].[Posts] ([UserId], [CreatedUtc])
    INCLUDE ([PostId], [ParentPostId], [Body], [IsDeleted]);
GO
CREATE INDEX [IX_Posts_ReplyScoring]
    ON [content].[Posts] ([ParentPostId], [IsDeleted])
    INCLUDE ([ReplyResponse]);
