CREATE TABLE auth.ConfidenceSnapshots
(
	SnapshotDateUtc DATE NOT NULL,
	UserId UNIQUEIDENTIFIER NOT NULL,
	Confidence DECIMAL(5,4) NOT NULL CONSTRAINT DF_ConfidenceSnapshots_Confidence DEFAULT (0),
	EMail DECIMAL(5,4) NOT NULL CONSTRAINT DF_ConfidenceSnapshots_EMail DEFAULT (0),
	Phone DECIMAL(5,4) NOT NULL CONSTRAINT DF_ConfidenceSnapshots_Phone DEFAULT (0),
	A DECIMAL(5,4) NOT NULL CONSTRAINT DF_ConfidenceSnapshots_A DEFAULT (0),
	P DECIMAL(5,4) NOT NULL CONSTRAINT DF_ConfidenceSnapshots_P DEFAULT (0),
	R DECIMAL(5,4) NOT NULL CONSTRAINT DF_ConfidenceSnapshots_R DEFAULT (0),

	CONSTRAINT PK_ConfidenceSnapshots PRIMARY KEY (SnapshotDateUtc, UserId),
	CONSTRAINT FK_ConfidenceSnapshots_Users
		FOREIGN KEY (UserId) REFERENCES auth.Users(UserId),
	CONSTRAINT CK_ConfidenceSnapshots_Confidence CHECK (Confidence BETWEEN 0 AND 1),
	CONSTRAINT CK_ConfidenceSnapshots_EMail CHECK (EMail BETWEEN 0 AND 1),
	CONSTRAINT CK_ConfidenceSnapshots_Phone CHECK (Phone BETWEEN 0 AND 1),
	CONSTRAINT CK_ConfidenceSnapshots_A CHECK (A BETWEEN 0 AND 1),
	CONSTRAINT CK_ConfidenceSnapshots_PValue CHECK (P BETWEEN 0 AND 1),
	CONSTRAINT CK_ConfidenceSnapshots_R CHECK (R BETWEEN 0 AND 1)
);
GO
CREATE INDEX IX_ConfidenceSnapshots_UserDate
	ON auth.ConfidenceSnapshots (UserId, SnapshotDateUtc DESC);
GO
