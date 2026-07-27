USE [MeridienGeomatique];
GO

IF OBJECT_ID('dbo.ContactMessages', 'U') IS NOT NULL
BEGIN
    DROP TABLE dbo.ContactMessages;
END
GO

CREATE TABLE dbo.ContactMessages (
    Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    FullName NVARCHAR(120) NOT NULL,
    Email NVARCHAR(120) NOT NULL,
    Phone NVARCHAR(50) NULL,
    Message NVARCHAR(MAX) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE()
);
GO

CREATE INDEX IX_ContactMessages_CreatedAt
    ON dbo.ContactMessages (CreatedAt);
GO
