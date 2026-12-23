# Hotel Booking Management API

A RESTful API for managing hotels, rooms, bookings, simulated payments and reviews. It is a backend only: you use it through Swagger UI.

Built with .NET 10, ASP.NET Core, EF Core, SQL Server, ASP.NET Core Identity, JWT, FluentValidation, Mapster, Serilog and xUnit.

## Features

- **Accounts:** registration, login, refresh token rotation, logout, and the Admin and Customer roles
- **Hotels and rooms:** management for admins, soft delete, amenities, filters and paging
- **Search:** hotels and free rooms by city, dates, guests, price and rating
- **Bookings:** server-side pricing, a status workflow, and holds that expire
- **Payments:** simulated, with one active payment per booking and a refund on cancellation
- **Reviews:** one per completed booking, with the average shown on each hotel

## Getting started

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and SQL Server. The default connection is `.\SQLEXPRESS` with Windows authentication. To use another server, change `ConnectionStrings:DefaultConnection` in `src/HotelBooking.API/appsettings.Development.json`.

Run these from the repository root, in PowerShell:

```powershell
dotnet tool restore
./scripts/setup-dev-secrets.ps1
dotnet ef database update -p src/HotelBooking.Infrastructure -s src/HotelBooking.API
dotnet run --project src/HotelBooking.API --launch-profile http
```

Then open <http://localhost:5201/swagger>.

The script generates the JWT key and the passwords of two accounts, and stores them in .NET user secrets, outside the repository. Show them with:

```powershell
dotnet user-secrets list --project src/HotelBooking.API
```

| Account | Secrets | Purpose |
|---|---|---|
| Admin | `SeedAdmin:Email`, `SeedAdmin:Password` | Manages everything |
| Demo customer | `SeedDemo:Email`, `SeedDemo:Password` | Has a completed stay, so you can try reviews right away. Development only |

## Try it in Swagger

Every request body comes with a valid example. To sign in, send `POST /auth/login`, copy `accessToken`, click **Authorize** and paste it. The token lasts 15 minutes.

1. Sign in as the admin.
2. Add a city, a hotel category and a hotel.
3. Add a room type, and a room in the hotel.
4. Register a customer and sign in as that customer.
5. Find the hotel with `GET /hotels/search` and a free room with `GET /rooms/availability`.
6. Book the room with `POST /bookings`.
7. Pay with `POST /payments`. As the admin, mark the payment `Paid`.
8. As the admin, confirm the booking.
9. See the booking in `GET /bookings/my-bookings`. A review needs a completed stay, so sign in as the demo customer and review their booking.
10. Book the same room and dates again. The answer is `409 Room is not available`.

Use the ids from your own responses in place of the ones in the examples.

## How double booking is prevented

Checking that a room is free and then inserting a booking isn't enough: two requests can both see a free room. So every change to a booking or its payment runs in a transaction that first locks the room's row:

```text
Request A: lock room -> no overlap -> insert -> commit -> 201
Request B: ........... waits for the lock .......... -> finds A's booking -> 409
```

- The lock is `UPDLOCK` on one row of `Rooms`, so different rooms never wait for each other.
- It lives in the database, so it also works with several instances of the API.
- Deactivating a room or a hotel uses locks too, so it can't race with a new booking.
- A stay may start on the day another one ends.

`BookingConcurrencyTests` sends 20 parallel requests for one room to a real SQL Server and expects exactly one booking.

## Booking workflow

| From | To | Who | Condition |
|---|---|---|---|
| Pending | Confirmed | Admin | Paid, or a cash payment is registered |
| Pending, Confirmed | Cancelled | Owner, Admin | Customers can cancel until the day before check-in. A paid payment is refunded |
| Confirmed | Completed | Admin | Paid, and on or after the check-out date |

A new booking holds the room for 30 minutes. Registering a payment stops that clock until an admin marks the payment as paid or failed. A failed payment starts a new 30 minutes.

## Endpoints

All paths start with `/api/v1`. "Owner" means the customer the record belongs to.

| Area | Endpoints | Access |
|---|---|---|
| Auth | `POST /auth/register`, `/auth/login`, `/auth/refresh-token` | Public |
| | `POST /auth/logout`, `GET` and `PUT /auth/profile` | Signed in |
| Hotels | `GET /hotels`, `/hotels/{id}`, `/hotels/search` | Public |
| | `POST /hotels`, `PUT` and `DELETE /hotels/{id}` | Admin |
| Rooms | `GET /rooms`, `/rooms/{id}`, `/rooms/availability`, `/hotels/{hotelId}/rooms` | Public |
| | `POST /hotels/{hotelId}/rooms`, `PUT` and `DELETE /rooms/{id}` | Admin |
| Bookings | `POST /bookings`, `GET /bookings/my-bookings` | Signed in |
| | `GET /bookings/{id}`, `PATCH /bookings/{id}/cancel` | Owner, Admin |
| | `GET /bookings`, `PUT /bookings/{id}`, `PATCH /bookings/{id}/confirm`, `/complete` | Admin |
| Payments | `POST /payments`, `GET /payments/my-payments` | Signed in |
| | `GET /payments/{id}` | Owner, Admin |
| | `PATCH /payments/{id}/status` | Admin |
| Reviews | `GET /hotels/{hotelId}/reviews` | Public |
| | `POST /reviews`, `PUT /reviews/{id}` | Owner |
| | `DELETE /reviews/{id}` | Owner, Admin |
| | `GET /reviews` | Admin |
| Lookups | `GET /lookups/...` | Public |
| | `POST`, `PUT`, `DELETE` for cities, hotel categories, room types and amenities | Admin |

`GET /health` reports whether the API can reach its database.

## Responses

```json
{ "success": true, "message": "Hotel retrieved successfully", "data": { "id": 1 } }
```

Errors are [ProblemDetails](https://www.rfc-editor.org/rfc/rfc9457) with the same `success` and `message` fields, a list of `errors` and a `traceId`.

| Status | Meaning |
|---|---|
| 400 | The request is malformed or fails validation |
| 401, 403 | Not signed in, or not allowed |
| 404 | Not found. Also used for other customers' bookings and payments, so ids can't be probed |
| 409 | Conflicts with the current state, for example a booked room or a duplicate |
| 422 | Breaks a business rule, for example too many guests |
| 429 | Too many login or register requests. `Retry-After` says how long to wait |

## Project structure

```text
src/
  HotelBooking.Domain          Entities and business rules, with no dependencies
  HotelBooking.Application     Services, DTOs, validation and repository interfaces
  HotelBooking.Infrastructure  EF Core, repositories, locks, Identity and tokens
  HotelBooking.API             Controllers, error handling and Swagger
tests/
  HotelBooking.UnitTests         Domain rules and the dependencies between the layers
  HotelBooking.IntegrationTests  The whole API against a real SQL Server
```

## Database

The core tables and how they relate:

```mermaid
erDiagram
    USERS ||--o{ BOOKINGS : makes
    USERS ||--o{ REVIEWS : writes
    HOTELS ||--o{ ROOMS : has
    HOTELS ||--o{ REVIEWS : receives
    ROOMS ||--o{ BOOKINGS : "booked in"
    BOOKINGS ||--o{ PAYMENTS : has
    BOOKINGS ||--o| REVIEWS : verifies

    USERS {
        int Id PK
        string FullName
        string Email UK
    }
    HOTELS {
        int Id PK
        string Name
        bool IsActive
    }
    ROOMS {
        int Id PK
        int HotelId FK
        string RoomNumber
        int Capacity
        decimal PricePerNight
    }
    BOOKINGS {
        int Id PK
        int UserId FK
        int RoomId FK
        date CheckIn
        date CheckOut
        decimal TotalAmount
        int StatusId FK
    }
    PAYMENTS {
        int Id PK
        int BookingId FK
        decimal Amount
        int StatusId FK
    }
    REVIEWS {
        int Id PK
        int UserId FK
        int HotelId FK
        int BookingId FK, UK
        int Rating
    }
```

The full diagram, with the lookup, role, token and amenity tables, is in [docs/ERD.md](docs/ERD.md).

## Tests

```powershell
dotnet test
```

The integration tests need SQL Server on `.\SQLEXPRESS`. They **drop and recreate** a database called `HotelBooking_Tests`, and never touch the development database.

## Configuration

| Setting | Default | Meaning |
|---|---|---|
| `Booking:HoldMinutes` | 30 | How long an unpaid booking holds its room |
| `Booking:TimeZone` | `Africa/Cairo` | Decides what "today" is |
| `Jwt:AccessTokenMinutes` | 15 | Access token lifetime |
| `Jwt:RefreshTokenDays` | 7 | Refresh token lifetime |
| `RateLimiting:AuthRequestsPerMinute` | 10 | Login and register requests per IP address |

Outside development, pass `ConnectionStrings__DefaultConnection`, `Jwt__Key`, `SeedAdmin__Email` and `SeedAdmin__Password` as environment variables. Behind a reverse proxy, also set up [forwarded headers](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer). Without them, all users share the proxy's address and its login limit.
