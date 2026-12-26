CREATE TABLE auth.UserActivityDays
(
	UserId UNIQUEIDENTIFIER NOT NULL,
	ActivityDateUtc DATE NOT NULL,
	LoggedIn BIT NOT NULL CONSTRAINT DF_UserActivityDays_LoggedIn DEFAULT (0),
	ReadContent BIT NOT NULL CONSTRAINT DF_UserActivityDays_ReadContent DEFAULT (0),

	CONSTRAINT PK_UserActivityDays PRIMARY KEY (UserId, ActivityDateUtc),
	CONSTRAINT FK_UserActivityDays_Users
		FOREIGN KEY (UserId) REFERENCES auth.Users(UserId)
);
GO
