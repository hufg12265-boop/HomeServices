/* =====================================================================
   Home Services Platform - SQL Server Schema
   Run in SSMS: the script creates the database, tables, constraints,
   indexes, one trigger, and seed data for service categories.

   Notes:
   - With ASP.NET Identity, the Users table below maps to AspNetUsers.
     EF Core Migrations will generate the Identity tables for you;
     this script is the reference design (and what the ERD shows).
   - Money columns use DECIMAL(10,2). Dates use DATETIME2 (UTC).
   ===================================================================== */

IF DB_ID('HomeServicesDb') IS NULL
    CREATE DATABASE HomeServicesDb;
GO
USE HomeServicesDb;
GO

/* ---------------------------------------------------------------
   1) Users
   --------------------------------------------------------------- */
CREATE TABLE Users (
    Id            INT IDENTITY(1,1) PRIMARY KEY,
    FullName      NVARCHAR(150)  NOT NULL,
    Email         NVARCHAR(256)  NOT NULL,
    PasswordHash  NVARCHAR(512)  NOT NULL,
    PhoneNumber   NVARCHAR(20)   NULL,
    Role          NVARCHAR(20)   NOT NULL,
    IsActive      BIT            NOT NULL DEFAULT 1,
    CreatedAt     DATETIME2      NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_Users_Email UNIQUE (Email),
    CONSTRAINT CK_Users_Role CHECK (Role IN ('Customer','Provider','Admin'))
);

CREATE TABLE CustomerProfiles (
    UserId          INT PRIMARY KEY,
    DefaultAddress  NVARCHAR(300) NULL,
    City            NVARCHAR(100) NULL,
    CONSTRAINT FK_CustomerProfiles_Users FOREIGN KEY (UserId) REFERENCES Users(Id)
);

CREATE TABLE ProviderProfiles (
    UserId              INT PRIMARY KEY,
    Bio                 NVARCHAR(1000) NULL,
    ExperienceYears     TINYINT        NOT NULL DEFAULT 0,
    VerificationStatus  NVARCHAR(20)   NOT NULL DEFAULT 'Pending',
    RejectionReason     NVARCHAR(500)  NULL,
    AverageRating       DECIMAL(3,2)   NOT NULL DEFAULT 0,
    RatingsCount        INT            NOT NULL DEFAULT 0,
    CreatedAt           DATETIME2      NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_ProviderProfiles_Users FOREIGN KEY (UserId) REFERENCES Users(Id),
    CONSTRAINT CK_ProviderProfiles_Verification
        CHECK (VerificationStatus IN ('Pending','Approved','Rejected'))
);

CREATE TABLE ProviderDocuments (
    Id            INT IDENTITY(1,1) PRIMARY KEY,
    ProviderId    INT           NOT NULL,
    DocumentType  NVARCHAR(50)  NOT NULL,   -- NationalId, Certificate, ...
    FileUrl       NVARCHAR(500) NOT NULL,
    UploadedAt    DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_ProviderDocuments_Provider FOREIGN KEY (ProviderId)
        REFERENCES ProviderProfiles(UserId) ON DELETE CASCADE
);

/* ---------------------------------------------------------------
   2) Services
   --------------------------------------------------------------- */
CREATE TABLE ServiceCategories (
    Id           INT IDENTITY(1,1) PRIMARY KEY,
    Name         NVARCHAR(100) NOT NULL,
    Description  NVARCHAR(500) NULL,
    IsActive     BIT           NOT NULL DEFAULT 1,
    CONSTRAINT UQ_ServiceCategories_Name UNIQUE (Name)
);

CREATE TABLE ProviderServices (
    Id           INT IDENTITY(1,1) PRIMARY KEY,
    ProviderId   INT           NOT NULL,
    CategoryId   INT           NOT NULL,
    Title        NVARCHAR(150) NOT NULL,    -- e.g. Housekeeping, Cooking
    Description  NVARCHAR(1000) NULL,
    IsActive     BIT           NOT NULL DEFAULT 1,
    CONSTRAINT FK_ProviderServices_Provider FOREIGN KEY (ProviderId)
        REFERENCES ProviderProfiles(UserId),
    CONSTRAINT FK_ProviderServices_Category FOREIGN KEY (CategoryId)
        REFERENCES ServiceCategories(Id)
);

CREATE TABLE ServicePrices (
    Id                 INT IDENTITY(1,1) PRIMARY KEY,
    ProviderServiceId  INT           NOT NULL,
    BookingType        NVARCHAR(20)  NOT NULL,
    Price              DECIMAL(10,2) NOT NULL,
    CONSTRAINT FK_ServicePrices_Service FOREIGN KEY (ProviderServiceId)
        REFERENCES ProviderServices(Id) ON DELETE CASCADE,
    CONSTRAINT UQ_ServicePrices UNIQUE (ProviderServiceId, BookingType),
    CONSTRAINT CK_ServicePrices_Type CHECK (BookingType IN
        ('Hourly','Daily','Monthly','Yearly','PerSession','PerVisit','PerRequest')),
    CONSTRAINT CK_ServicePrices_Price CHECK (Price > 0)
);

CREATE TABLE ProviderAvailability (
    Id          INT IDENTITY(1,1) PRIMARY KEY,
    ProviderId  INT     NOT NULL,
    DayOfWeek   TINYINT NOT NULL,           -- 0 = Sunday ... 6 = Saturday
    StartTime   TIME    NOT NULL,
    EndTime     TIME    NOT NULL,
    CONSTRAINT FK_Availability_Provider FOREIGN KEY (ProviderId)
        REFERENCES ProviderProfiles(UserId) ON DELETE CASCADE,
    CONSTRAINT CK_Availability_Day  CHECK (DayOfWeek BETWEEN 0 AND 6),
    CONSTRAINT CK_Availability_Time CHECK (EndTime > StartTime)
);

/* ---------------------------------------------------------------
   3) Bookings
   --------------------------------------------------------------- */
CREATE TABLE Bookings (
    Id                  INT IDENTITY(1,1) PRIMARY KEY,
    CustomerId          INT           NOT NULL,
    ProviderId          INT           NOT NULL,
    ProviderServiceId   INT           NOT NULL,
    BookingType         NVARCHAR(20)  NOT NULL,
    StartDateTime       DATETIME2     NOT NULL,
    EndDateTime         DATETIME2     NOT NULL,
    Address             NVARCHAR(300) NOT NULL,
    Notes               NVARCHAR(500) NULL,
    TotalPrice          DECIMAL(10,2) NOT NULL,
    Status              NVARCHAR(20)  NOT NULL DEFAULT 'Pending',
    CancellationReason  NVARCHAR(500) NULL,
    CreatedAt           DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt           DATETIME2     NULL,
    CONSTRAINT FK_Bookings_Customer FOREIGN KEY (CustomerId) REFERENCES Users(Id),
    CONSTRAINT FK_Bookings_Provider FOREIGN KEY (ProviderId) REFERENCES ProviderProfiles(UserId),
    CONSTRAINT FK_Bookings_Service  FOREIGN KEY (ProviderServiceId) REFERENCES ProviderServices(Id),
    CONSTRAINT CK_Bookings_Dates  CHECK (EndDateTime > StartDateTime),
    CONSTRAINT CK_Bookings_Total  CHECK (TotalPrice >= 0),
    CONSTRAINT CK_Bookings_Type   CHECK (BookingType IN
        ('Hourly','Daily','Monthly','Yearly','PerSession','PerVisit','PerRequest')),
    CONSTRAINT CK_Bookings_Status CHECK (Status IN
        ('Pending','Accepted','Confirmed','InProgress','Completed','Cancelled','Disputed'))
);

CREATE INDEX IX_Bookings_Provider_Dates ON Bookings (ProviderId, StartDateTime, EndDateTime)
    INCLUDE (Status);
CREATE INDEX IX_Bookings_Customer ON Bookings (CustomerId, CreatedAt DESC);

CREATE TABLE BookingStatusHistory (
    Id               INT IDENTITY(1,1) PRIMARY KEY,
    BookingId        INT          NOT NULL,
    Status           NVARCHAR(20) NOT NULL,
    ChangedByUserId  INT          NULL,
    Note             NVARCHAR(500) NULL,
    ChangedAt        DATETIME2    NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_StatusHistory_Booking FOREIGN KEY (BookingId)
        REFERENCES Bookings(Id) ON DELETE CASCADE,
    CONSTRAINT FK_StatusHistory_User FOREIGN KEY (ChangedByUserId) REFERENCES Users(Id)
);

CREATE TABLE Payments (
    Id              INT IDENTITY(1,1) PRIMARY KEY,
    BookingId       INT           NOT NULL,
    Amount          DECIMAL(10,2) NOT NULL,
    Method          NVARCHAR(20)  NOT NULL,
    Status          NVARCHAR(20)  NOT NULL DEFAULT 'Pending',
    TransactionRef  NVARCHAR(100) NULL,
    PaidAt          DATETIME2     NULL,
    RefundedAt      DATETIME2     NULL,
    CreatedAt       DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Payments_Booking FOREIGN KEY (BookingId) REFERENCES Bookings(Id),
    CONSTRAINT CK_Payments_Amount CHECK (Amount > 0),
    CONSTRAINT CK_Payments_Method CHECK (Method IN ('Cash','Card','Wallet')),
    CONSTRAINT CK_Payments_Status CHECK (Status IN ('Pending','Paid','Failed','Refunded'))
);

/* ---------------------------------------------------------------
   4) Reviews, Complaints, Notifications
   --------------------------------------------------------------- */
CREATE TABLE Reviews (
    Id          INT IDENTITY(1,1) PRIMARY KEY,
    BookingId   INT           NOT NULL,
    CustomerId  INT           NOT NULL,
    ProviderId  INT           NOT NULL,
    Rating      TINYINT       NOT NULL,
    Comment     NVARCHAR(1000) NULL,
    IsHidden    BIT           NOT NULL DEFAULT 0,   -- admin moderation
    CreatedAt   DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_Reviews_Booking UNIQUE (BookingId),   -- one review per booking
    CONSTRAINT FK_Reviews_Booking  FOREIGN KEY (BookingId)  REFERENCES Bookings(Id),
    CONSTRAINT FK_Reviews_Customer FOREIGN KEY (CustomerId) REFERENCES Users(Id),
    CONSTRAINT FK_Reviews_Provider FOREIGN KEY (ProviderId) REFERENCES ProviderProfiles(UserId),
    CONSTRAINT CK_Reviews_Rating CHECK (Rating BETWEEN 1 AND 5)
);

CREATE TABLE Complaints (
    Id                  INT IDENTITY(1,1) PRIMARY KEY,
    UserId              INT           NOT NULL,     -- who opened it
    BookingId           INT           NULL,         -- NULL = general support request
    Subject             NVARCHAR(200) NOT NULL,
    Description         NVARCHAR(2000) NOT NULL,
    Status              NVARCHAR(20)  NOT NULL DEFAULT 'Open',
    AdminResponse       NVARCHAR(2000) NULL,
    ResolvedByAdminId   INT           NULL,
    CreatedAt           DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
    ResolvedAt          DATETIME2     NULL,
    CONSTRAINT FK_Complaints_User    FOREIGN KEY (UserId) REFERENCES Users(Id),
    CONSTRAINT FK_Complaints_Booking FOREIGN KEY (BookingId) REFERENCES Bookings(Id),
    CONSTRAINT FK_Complaints_Admin   FOREIGN KEY (ResolvedByAdminId) REFERENCES Users(Id),
    CONSTRAINT CK_Complaints_Status CHECK (Status IN ('Open','InReview','Resolved','Rejected'))
);

CREATE TABLE Notifications (
    Id         INT IDENTITY(1,1) PRIMARY KEY,
    UserId     INT           NOT NULL,
    Title      NVARCHAR(150) NOT NULL,
    Message    NVARCHAR(500) NOT NULL,
    Type       NVARCHAR(30)  NULL,                  -- BookingCreated, BookingAccepted, ...
    IsRead     BIT           NOT NULL DEFAULT 0,
    CreatedAt  DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Notifications_User FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
);
CREATE INDEX IX_Notifications_User ON Notifications (UserId, IsRead, CreatedAt DESC);
GO

/* ---------------------------------------------------------------
   5) Business rule: a provider must not have overlapping bookings.
   The API checks this too; the trigger is the database safety net.
   (With EF Core: entity.ToTable(t => t.HasTrigger("TR_Bookings_NoOverlap")))
   --------------------------------------------------------------- */
CREATE TRIGGER TR_Bookings_NoOverlap ON Bookings
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (
        SELECT 1
        FROM inserted i
        JOIN Bookings b
          ON b.ProviderId = i.ProviderId
         AND b.Id <> i.Id
         AND b.Status IN ('Accepted','Confirmed','InProgress')
         AND b.StartDateTime < i.EndDateTime
         AND b.EndDateTime   > i.StartDateTime
        WHERE i.Status IN ('Accepted','Confirmed','InProgress')
    )
    BEGIN
        RAISERROR('Provider already has an overlapping booking in this period.', 16, 1);
        ROLLBACK TRANSACTION;
    END
END;
GO

/* ---------------------------------------------------------------
   6) Seed data
   --------------------------------------------------------------- */
INSERT INTO ServiceCategories (Name, Description) VALUES
 (N'Domestic Workers', N'Housekeeping, cooking, household assistance'),
 (N'Home Nursing',     N'Home nursing and elderly assistance'),
 (N'Physiotherapy',    N'Home physiotherapy sessions'),
 (N'Drivers',          N'Personal and family drivers'),
 (N'Cleaning',         N'Home and specialized cleaning'),
 (N'Maintenance',      N'Electrical, plumbing, AC and appliance services');
GO
