/* =====================================================================
   Part 4 - schema changes to match the Flutter UI
   Safe to run more than once. Run it in SSMS on HomeServicesDb.
   ===================================================================== */
USE HomeServicesDb;
GO

/* ---- Users: date of birth, address, language, notifications setting ---- */
IF COL_LENGTH('Users', 'DateOfBirth') IS NULL
    ALTER TABLE Users ADD DateOfBirth DATE NULL;
IF COL_LENGTH('Users', 'Address') IS NULL
    ALTER TABLE Users ADD Address NVARCHAR(300) NULL;
IF COL_LENGTH('Users', 'Language') IS NULL
    ALTER TABLE Users ADD Language NVARCHAR(5) NOT NULL CONSTRAINT DF_Users_Language DEFAULT 'en';
IF COL_LENGTH('Users', 'NotificationsEnabled') IS NULL
    ALTER TABLE Users ADD NotificationsEnabled BIT NOT NULL CONSTRAINT DF_Users_NotificationsEnabled DEFAULT 1;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Users_Language')
    ALTER TABLE Users ADD CONSTRAINT CK_Users_Language CHECK (Language IN ('en', 'ar'));
GO

/* ---- ProviderProfiles: job title line + "available for new requests" switch ---- */
IF COL_LENGTH('ProviderProfiles', 'Headline') IS NULL
    ALTER TABLE ProviderProfiles ADD Headline NVARCHAR(150) NULL;
IF COL_LENGTH('ProviderProfiles', 'IsAvailable') IS NULL
    ALTER TABLE ProviderProfiles ADD IsAvailable BIT NOT NULL CONSTRAINT DF_ProviderProfiles_IsAvailable DEFAULT 1;
GO

/* ---- Bookings: quantity (hours / months / years / units) ---- */
IF COL_LENGTH('Bookings', 'Quantity') IS NULL
    ALTER TABLE Bookings ADD Quantity INT NOT NULL CONSTRAINT DF_Bookings_Quantity DEFAULT 1;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Bookings_Quantity')
    ALTER TABLE Bookings ADD CONSTRAINT CK_Bookings_Quantity CHECK (Quantity > 0);
GO

/* ---- Identity documents for ALL accounts (National ID + Criminal Record) ---- */
IF OBJECT_ID('UserDocuments', 'U') IS NULL
CREATE TABLE UserDocuments (
    Id            INT IDENTITY(1,1) PRIMARY KEY,
    UserId        INT           NOT NULL,
    DocumentType  NVARCHAR(20)  NOT NULL,
    FileName      NVARCHAR(260) NOT NULL,
    StoredPath    NVARCHAR(500) NOT NULL,
    ContentType   NVARCHAR(100) NOT NULL,
    SizeBytes     INT           NOT NULL,
    UploadedAt    DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_UserDocuments_Users FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE,
    CONSTRAINT UQ_UserDocuments UNIQUE (UserId, DocumentType),
    CONSTRAINT CK_UserDocuments_Type CHECK (DocumentType IN ('NationalId', 'CriminalRecord'))
);
GO

/* ---- Favorites (customer -> provider) ---- */
IF OBJECT_ID('Favorites', 'U') IS NULL
CREATE TABLE Favorites (
    CustomerId  INT       NOT NULL,
    ProviderId  INT       NOT NULL,
    CreatedAt   DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_Favorites PRIMARY KEY (CustomerId, ProviderId),
    CONSTRAINT FK_Favorites_Customer FOREIGN KEY (CustomerId) REFERENCES Users(Id) ON DELETE CASCADE,
    CONSTRAINT FK_Favorites_Provider FOREIGN KEY (ProviderId) REFERENCES ProviderProfiles(UserId)
);
GO

/* ---- Optional demo data for the presentation (edit the ids, then remove the comment marks) ----
-- UPDATE ProviderProfiles
--    SET Headline = N'Full-time & Hourly Housekeeping', AverageRating = 4.9, RatingsCount = 134, ExperienceYears = 6
--  WHERE UserId = 2;
*/
