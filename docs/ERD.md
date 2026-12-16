# Database design (ERD)

16 tables in SQL Server (`HomeServicesDb`). GitHub draws the diagram below automatically.
To use it in a report, paste the diagram code into https://mermaid.live and export it as PNG or SVG.

```mermaid
erDiagram
    Users ||--o| CustomerProfiles : "has"
    Users ||--o| ProviderProfiles : "has"
    Users ||--o{ UserDocuments : "uploads"
    Users ||--o{ Bookings : "places"
    Users ||--o{ Notifications : "receives"
    Users ||--o{ Complaints : "opens"
    Users ||--o{ Favorites : "saves"
    ProviderProfiles ||--o{ Favorites : "is saved in"
    ProviderProfiles ||--o{ ProviderDocuments : "uploads"
    ProviderProfiles ||--o{ ProviderServices : "offers"
    ProviderProfiles ||--o{ ProviderAvailability : "sets"
    ProviderProfiles ||--o{ Bookings : "receives"
    ProviderProfiles ||--o{ Reviews : "gets"
    ServiceCategories ||--o{ ProviderServices : "groups"
    ProviderServices ||--o{ ServicePrices : "priced by"
    ProviderServices ||--o{ Bookings : "booked as"
    Bookings ||--o{ BookingStatusHistory : "tracks"
    Bookings ||--o{ Payments : "paid by"
    Bookings ||--o| Reviews : "rated by"
    Bookings |o--o{ Complaints : "about"

    Users {
        int Id PK
        string FullName
        string Email UK
        string PasswordHash
        string PhoneNumber
        date DateOfBirth
        string Address
        string Role
        string Language
        bit NotificationsEnabled
        bit IsActive
        datetime CreatedAt
    }
    CustomerProfiles {
        int UserId PK, FK
        string DefaultAddress
        string City
    }
    ProviderProfiles {
        int UserId PK, FK
        string Headline
        string Bio
        int ExperienceYears
        string VerificationStatus
        string RejectionReason
        bit IsAvailable
        decimal AverageRating
        int RatingsCount
    }
    UserDocuments {
        int Id PK
        int UserId FK
        string DocumentType UK
        string FileName
        string StoredPath
        string ContentType
        int SizeBytes
        datetime UploadedAt
    }
    ProviderDocuments {
        int Id PK
        int ProviderId FK
        string DocumentType
        string FileUrl
        datetime UploadedAt
    }
    ServiceCategories {
        int Id PK
        string Name UK
        string Description
        bit IsActive
    }
    ProviderServices {
        int Id PK
        int ProviderId FK
        int CategoryId FK
        string Title
        string Description
        bit IsActive
    }
    ServicePrices {
        int Id PK
        int ProviderServiceId FK
        string BookingType
        decimal Price
    }
    ProviderAvailability {
        int Id PK
        int ProviderId FK
        int DayOfWeek
        time StartTime
        time EndTime
    }
    Favorites {
        int CustomerId PK, FK
        int ProviderId PK, FK
        datetime CreatedAt
    }
    Bookings {
        int Id PK
        int CustomerId FK
        int ProviderId FK
        int ProviderServiceId FK
        string BookingType
        int Quantity
        datetime StartDateTime
        datetime EndDateTime
        string Address
        decimal TotalPrice
        string Status
        string CancellationReason
        datetime CreatedAt
    }
    BookingStatusHistory {
        int Id PK
        int BookingId FK
        string Status
        int ChangedByUserId FK
        string Note
        datetime ChangedAt
    }
    Payments {
        int Id PK
        int BookingId FK
        decimal Amount
        string Method
        string Status
        string TransactionRef
        datetime PaidAt
    }
    Reviews {
        int Id PK
        int BookingId FK, UK
        int CustomerId FK
        int ProviderId FK
        int Rating
        string Comment
        bit IsHidden
    }
    Complaints {
        int Id PK
        int UserId FK
        int BookingId FK
        string Subject
        string Description
        string Status
        string AdminResponse
        int ResolvedByAdminId FK
    }
    Notifications {
        int Id PK
        int UserId FK
        string Title
        string Message
        string Type
        bit IsRead
        datetime CreatedAt
    }
```

## Notes

- **Users** keeps one row per account. `Role` is `Customer`, `Provider` or `Admin`. Profile data lives in `CustomerProfiles` and `ProviderProfiles` (one-to-one).
- **UserDocuments** stores the National ID and Criminal Record photos of every account (the files are on the server disk, only the path is stored). One row per user and document type.
- **ProviderServices** and **ServicePrices**: each provider offers services, and each service has one price per booking type (`Hourly`, `Daily`, `Monthly`, `Yearly`, `PerSession`, `PerVisit`, `PerRequest`).
- **Bookings** keeps the booking type, the quantity, the time range and the total price. `BookingStatusHistory` records every status change.
- **Favorites** has a composite primary key (`CustomerId`, `ProviderId`).
- `Payments`, `Reviews` and `Complaints` are designed in the database but their API endpoints are not implemented yet.

## Rules enforced by the database

- Unique email, unique category name, unique price per service and booking type, one review per booking.
- `CHECK` constraints on roles, statuses, booking types, rating (1 to 5), prices and quantity (greater than 0), and `EndDateTime` after `StartDateTime`.
- Trigger `TR_Bookings_NoOverlap`: a provider cannot have two overlapping bookings in the statuses `Accepted`, `Confirmed` or `InProgress`.
