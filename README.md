# Artisans App — Backend & Admin Console

A mobile marketplace that helps customers find trusted, verified local artisans (plumbers,
electricians, carpenters, masons and more). This repository holds the **ASP.NET Core 8 backend**
and a **web admin console**. The customer and artisan apps (React Native, per the spec) talk to
this API.

Built to the MVP requirements specification (v1.0). Where a requirement ID like `SR-10` or
`UR-C7` appears in the code, it points back to that document.

## What's in the box

| Layer | Tech |
|---|---|
| API | ASP.NET Core 8 Web API (controllers), JWT auth |
| Data | Entity Framework Core 8, PostgreSQL (SQLite for local dev) |
| Auth | Phone one-time code (OTP) → JWT; roles: customer, artisan, admin |
| Images | ImageSharp compression + previews; ID docs in private storage |
| Admin | Static web console served at `/admin` |
| Tests | xUnit unit + integration tests (real pipeline on throwaway SQLite) |

## Running it locally

**Prerequisites:** .NET 8 SDK. (PostgreSQL optional — dev uses SQLite out of the box.)

```bash
cd src/Artisans.Api
dotnet run
```

Then open:

- **Admin console:** http://localhost:5080/admin (port shown in the console output)
- **API docs (Swagger):** http://localhost:5080/swagger
- **Health:** http://localhost:5080/health

In Development the database is SQLite and is created and seeded automatically, including a few
demo artisans, a demo customer and a seed **admin** (`+233200000000`). OTP codes are not sent by
SMS in dev — they are written to the console **and** returned in the API/login response, so you can
sign in to the admin console immediately.

### Using PostgreSQL

Start a database (or use your own) and run in the Production profile:

```bash
docker compose up -d db
cd src/Artisans.Api
ASPNETCORE_ENVIRONMENT=Production \
  Jwt__Key="$(openssl rand -base64 48)" \
  ConnectionStrings__Postgres="Host=localhost;Port=5432;Database=artisans;Username=postgres;Password=postgres" \
  dotnet run
```

`appsettings.json` defaults the provider to Postgres; `appsettings.Development.json` overrides it
to SQLite. Outside Development a strong `Jwt:Key` (≥ 32 chars) is **required** or the app refuses
to start.

## Tests

```bash
dotnet test
```

Covers distance maths, phone normalisation, the full OTP lifecycle (issue, expiry, attempt limits,
rate limiting, no-duplicate users), and end-to-end API flows (sign-in, search + distance sort,
review gating, role protection, and the verification → searchable journey).

## Key API routes

Auth
- `POST /api/auth/request-otp` `{ phone, role, acceptPrivacyPolicy }`
- `POST /api/auth/verify-otp` `{ phone, code }` → `{ token, role, ... }`
- `GET  /api/auth/me`

Discovery (public)
- `GET  /api/trades`, `GET /api/areas`
- `GET  /api/artisans?trade=&areaId=&lat=&lng=&minRating=&sort=distance|rating&page=&pageSize=`
- `GET  /api/artisans/{id}` · `GET /api/artisans/{id}/reviews`

Customer (auth)
- `POST /api/artisans/{id}/contact` `{ type: Call|WhatsApp }` → logs the tap, returns the number
- `POST /api/artisans/{id}/reviews` `{ rating, comment }` (must have contacted; one per artisan)
- `POST /api/reports` · `GET /api/me/contacts` · `PUT /api/me` · `DELETE /api/me`

Artisan (auth)
- `GET/PUT /api/me/artisan` · `PUT /api/me/artisan/availability`
- `POST /api/me/artisan/photos` (multipart) · `DELETE /api/me/artisan/photos/{id}`
- `POST /api/me/artisan/id-document` (multipart) → moves profile to Pending

Admin (auth, role Admin)
- `GET  /api/admin/verifications` · `GET /api/admin/id-documents/{id}`
- `POST /api/admin/artisans/{id}/approve|reject|suspend|restore`
- `GET  /api/admin/artisans` · `DELETE /api/admin/reviews/{id}`
- `GET  /api/admin/reports` · `POST /api/admin/reports/{id}/resolve`
- `GET  /api/admin/metrics?from=&to=`
- `GET/POST/PUT /api/admin/trades` · `GET/POST/PUT /api/admin/areas`

## Requirements coverage

Implemented: SR-1..SR-10, SR-12..SR-23, SR-25..SR-32 and the acceptance checks AC-1..AC-6.
Deferred for a later pass (marked *Should*/*Could* in the spec): status-change notifications
(SR-11, needs a push channel) and the review-reminder scheduler (SR-24, needs a background job).
Both have clear seams in the code.

## Project layout

```
src/Artisans.Api/
  Domain/          entities (User, ArtisanProfile, ContactEvent, Review, ...)
  Data/            AppDbContext, startup initializer, seeder
  Services/        OTP, geo distance, image processing, file storage, mapping
  Auth/            JWT issuing, current-user accessor
  Controllers/     auth, catalog, artisans, me, artisan self-service, reports, admin, media
  wwwroot/admin/   the admin console (HTML/CSS/JS)
tests/Artisans.Tests/
```

## Notes on trust & safety (spec §7.2)

- A **Verified** badge is shown only for admin-approved artisans, and only approved + available
  artisans appear in search.
- Reviews are allowed only from customers with a logged contact, one per artisan.
- ID documents live in private storage and are readable only through the admin endpoint.
- Account deletion removes personal data and ID documents and de-identifies kept contact events.

---

<img src="src/Artisans.Api/wwwroot/admin/black-ninja.svg" alt="" width="44" align="middle"> © 2026 Masked Group. All rights reserved.
