SET NOCOUNT ON;

IF N'$(DeploymentEnvironment)' = N'dev'
BEGIN
	:r .\Scripts\TestData\1_delete.sql
	:r .\Scripts\TestData\2_seed.sql
END;
