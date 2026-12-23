# Database ERD

Lookup tables all have the same two columns, `Id` and a unique `Name`.

```mermaid
erDiagram
    CITIES ||--o{ HOTELS : contains
    HOTEL_CATEGORIES ||--o{ HOTELS : classifies
    HOTELS ||--o{ HOTEL_AMENITIES : has
    AMENITIES ||--o{ HOTEL_AMENITIES : "assigned to"
    HOTELS ||--o{ ROOMS : contains
    ROOM_TYPES ||--o{ ROOMS : classifies
    ROOMS ||--o{ ROOM_AMENITIES : has
    AMENITIES ||--o{ ROOM_AMENITIES : "assigned to"
    USERS ||--o{ USER_ROLES : has
    ROLES ||--o{ USER_ROLES : "assigned to"
    USERS ||--o{ REFRESH_TOKENS : owns
    USERS ||--o{ BOOKINGS : creates
    ROOMS ||--o{ BOOKINGS : "reserved by"
    BOOKING_STATUSES ||--o{ BOOKINGS : "status of"
    BOOKINGS ||--o{ PAYMENTS : has
    PAYMENT_METHODS ||--o{ PAYMENTS : "method of"
    PAYMENT_STATUSES ||--o{ PAYMENTS : "status of"
    USERS ||--o{ REVIEWS : writes
    HOTELS ||--o{ REVIEWS : receives
    BOOKINGS ||--o| REVIEWS : verifies

    USERS {
        int Id PK
        string FullName
        string Email UK
        string PasswordHash
        string PhoneNumber
        bool IsActive
    }
    ROLES {
        int Id PK
        string Name UK
    }
    USER_ROLES {
        int UserId PK, FK
        int RoleId PK, FK
    }
    REFRESH_TOKENS {
        int Id PK
        int UserId FK
        string TokenHash UK
        datetimeoffset CreatedAt
        datetimeoffset ExpiresAt
        datetimeoffset RevokedAt
    }
    CITIES {
        int Id PK
        string Name UK
    }
    HOTEL_CATEGORIES {
        int Id PK
        string Name UK
    }
    ROOM_TYPES {
        int Id PK
        string Name UK
    }
    AMENITIES {
        int Id PK
        string Name UK
    }
    BOOKING_STATUSES {
        int Id PK
        string Name UK
    }
    PAYMENT_METHODS {
        int Id PK
        string Name UK
    }
    PAYMENT_STATUSES {
        int Id PK
        string Name UK
    }
    HOTELS {
        int Id PK
        string Name "unique with CityId"
        string Description
        string Address
        int CityId FK
        int CategoryId FK
        bool IsActive
        datetimeoffset CreatedAt
    }
    HOTEL_AMENITIES {
        int HotelId PK, FK
        int AmenityId PK, FK
    }
    ROOMS {
        int Id PK
        int HotelId FK
        int RoomTypeId FK
        string RoomNumber "unique with HotelId"
        int Capacity
        decimal PricePerNight
        string Description
        bool IsActive
    }
    ROOM_AMENITIES {
        int RoomId PK, FK
        int AmenityId PK, FK
    }
    BOOKINGS {
        int Id PK
        int UserId FK
        int RoomId FK
        int StatusId FK
        date CheckIn
        date CheckOut
        int NumberOfGuests
        decimal PricePerNight "price when booked"
        decimal TotalAmount
        datetimeoffset ExpiresAt
        datetimeoffset CreatedAt
        datetimeoffset CancelledAt
    }
    PAYMENTS {
        int Id PK
        int BookingId FK
        int PaymentMethodId FK
        int StatusId FK
        decimal Amount
        datetimeoffset CreatedAt
        datetimeoffset UpdatedAt
    }
    REVIEWS {
        int Id PK
        int UserId FK
        int HotelId FK
        int BookingId FK, UK
        int Rating "1 to 5"
        string Comment
        datetimeoffset CreatedAt
        datetimeoffset UpdatedAt
    }
```

## Status

| Tables | Status |
|---|---|
| Users, Roles, UserRoles, RefreshTokens | Done (Phases 1 and 2) |
| Hotels, HotelAmenities and all lookup tables | Done (Phase 3) |
| Rooms, RoomAmenities | Done (Phase 4) |
| Bookings | Done (Phase 5) |
| Payments, Reviews | Done (Phase 6) |

ASP.NET Core Identity also creates `UserClaims`, `UserLogins`, `UserTokens` and `RoleClaims`, which this project
does not use. `Users` and `Roles` have extra Identity columns that are not shown.
