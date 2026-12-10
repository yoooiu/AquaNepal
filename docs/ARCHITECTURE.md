# AquaNepal — System Architecture & Roadmap

AquaNepal is an aquarium business management system for a Kathmandu Valley aquarium
company. It combines a public marketing website with a secure, role-based back office
covering bookings, aquariums, maintenance, inventory, billing and reporting.

This document is the design reference for the build. **Phases 1–4 are implemented**;
later phases are added one module at a time, each with its own migration.

---

## 1. Technology stack

| Layer | Technology |
| --- | --- |
| Backend | ASP.NET Core MVC (.NET 10, C#) |
| Views | Razor `.cshtml`, HTML5, CSS3, vanilla JavaScript |
| UI | Bootstrap 5, Bootstrap Icons, custom ocean theme (`wwwroot/css/site.css`) |
| Database | Microsoft SQL Server (LocalDB for development, full SQL Server for deployment) |
| ORM | Entity Framework Core 10 (SQL Server provider, code-first migrations) |
| Auth | ASP.NET Core Identity (cookie authentication, hashed passwords) |
| Charts | Chart.js (dashboard and reports) |
| Currency | Nepalese Rupees (NPR), `decimal(18,2)` |

No SPA framework, no Node build step, no payment gateway in the initial scope.

---

## 2. Solution layout

```
AquaNepal.slnx
dotnet-tools.json                  dotnet-ef pinned to the EF Core version
docs/ARCHITECTURE.md               this document
AquaNepal.Web/
  Program.cs                       DI, Identity, EF Core, pipeline, DB bootstrap
  appsettings.json                 connection string + public company details
  Data/
    ApplicationDbContext.cs        EF Core context (Identity + business entities)
    DatabaseInitializer.cs         migrations on startup (dev) + role seeding
  Models/
    SiteInfo.cs                    strongly typed public contact settings
    Entities/                      EF Core entities (ApplicationUser, Customer, ...)
    ViewModels/                    view-only models passed to Razor views
  Services/                        business logic (one service per module)
    IPublicContentService.cs
    PublicContentService.cs
  Controllers/                     thin controllers; no business logic
    HomeController.cs
    PagesController.cs
  Views/
    _ViewImports.cshtml, _ViewStart.cshtml
    Shared/_LayoutPublic.cshtml    public website shell
    Shared/_LayoutAdmin.cshtml     admin shell (Phase 2)
    Shared/_PublicNavbar.cshtml, _PublicFooter.cshtml, _PageHeader.cshtml, _Alerts.cshtml
    Home/, Pages/                  public pages (including the booking form)
    Areas/Admin/...                admin views: dashboard, staff, customers, services, appointments
  wwwroot/
    css/site.css, js/site.js
    images/                        hero, gallery and section imagery
    lib/                           Bootstrap, Bootstrap Icons, jQuery validation
```

### Architectural rules

1. **Controllers stay thin.** They validate the request, call a service, and return a
   view or redirect with a `TempData` message.
2. **Services own business logic.** One interface per module (`ICustomerService`,
   `IAppointmentService`, ...) registered with dependency injection.
3. **Entities are never posted directly from forms.** Each form has a view model with its
   own validation attributes.
4. **Repository pattern is not used.** EF Core's `DbContext` and `DbSet` already provide
   unit-of-work and repository semantics; adding another layer would add code without value.
5. **Areas** separate the public site from `/Admin`, so the two layouts and navigation
   never mix.
6. **Shared partials** for page headers, alerts, empty states, tables and pagination keep
   the views consistent.

---

## 3. Database design

All tables use `int` identity primary keys, foreign keys with explicit delete behaviour,
and `decimal(18,2)` for money. Reference data uses unique indexes (SKU, invoice number,
appointment reference). Business records carry `CreatedAt`/`UpdatedAt`; entities that
users delete use `IsDeleted` soft deletion so history and reports stay intact.

### Identity & staff

| Entity | Key fields | Relationships |
| --- | --- | --- |
| `ApplicationUser` | FullName, Email, PhoneNumber, IsActive, CreatedAt | Identity user; 1–1 optional `Employee` |
| `Employee` | FullName, JobTitle, Phone, Email, Salary, JoiningDate, IsActive, UserId? | N–1 `ApplicationUser`; 1–N appointments, maintenance records |

Roles seeded: **Admin, Manager, Staff, Technician, Receptionist**.

### Customers & aquariums

| Entity | Key fields | Relationships |
| --- | --- | --- |
| `Customer` | FullName, PhoneNumber (display), PhoneNormalized (duplicate key), Email, Address, City, Notes, IsActive, CreatedAt, UpdatedAt | 1–N Aquariums, Appointments, Invoices |
| `Aquarium` | Code, Name, TankType, LengthCm, WidthCm, HeightCm, VolumeLitres, Location, InstalledOn, MaintenanceFrequency, Condition, Notes | N–1 Customer; 1–N Equipment, Inhabitants, WaterRecords, MaintenanceSchedules |
| `AquariumEquipment` | Name, EquipmentType, Brand, InstalledOn, WarrantyUntil, Notes | N–1 Aquarium |
| `AquariumInhabitant` | Quantity, AddedOn, Notes, ProductId? | N–1 Aquarium, N–1 Product (livestock) |
| `WaterParameterRecord` | RecordedAt, TemperatureC, Ph, Ammonia, Nitrite, Nitrate, Salinity, Notes | N–1 Aquarium |
| `MaintenanceSchedule` | Frequency, IntervalDays, NextDueDate, IsActive, Notes | N–1 Aquarium, N–1 Employee (technician) |
| `MaintenanceRecord` | CompletedOn, WaterChangePercent, TasksDone flags, Observations, Status | N–1 Aquarium, N–1 Employee, N–1 `MaintenanceSchedule`? |

### Services & appointments

| Entity | Key fields | Relationships |
| --- | --- | --- |
| `Service` | Name, Slug (unique), Description, BookingPrompt, BasePrice, DurationMinutes, IsActive, Icon | 1–N Appointments, InvoiceItems |
| `Appointment` | ReferenceNumber (unique), AppointmentDate, StartTime, EndTime, Status, AquariumType, Requirements, EstimatedCost, AdminNotes | N–1 Customer, Service, ApplicationUser (technician) |

`Status` enum: Pending → Confirmed → InProgress → Completed, plus Cancelled/Rejected.
The stage changes are validated by `AppointmentStatusRules`, so a Pending booking cannot
jump straight to Completed and a finished booking cannot be edited.

**Booking rules.** The end time is stored rather than recalculated, so changing a service’s
duration never rewrites history. When a technician is assigned, the service layer checks
their other Pending/Confirmed/InProgress appointments for that day and rejects an overlapping
window; back-to-back visits (one ending exactly when the next starts) are allowed. A booking
can be recorded without a technician (a public request) but cannot be **confirmed** until
one is assigned. The eight advertised services are seeded as reference data on first run,
and appointments may only be booked against an active service.

`Service.BookingPrompt` is the hint shown on the public booking page under
"What should we know?" once a service is chosen: for example, the repair prompt asks what
is broken, and the fish-health prompt asks which fish and what the visitor sees. Admins edit
it in Services → Edit; an empty prompt falls back to one general sentence, so a new service
is never left with the wrong wording. The migration that added the column filled the eight
seeded services, and fills a row only while it is still empty.

### Inventory & purchasing

| Entity | Key fields | Relationships |
| --- | --- | --- |
| `ProductCategory` | Name, Description, IsLivestock | 1–N Products |
| `Product` | SKU (unique), Name, Description, CostPrice, SellingPrice, StockQuantity, MinimumStockLevel, ImageUrl, IsActive | N–1 Category, Supplier; 1–N StockTransactions, InvoiceItems |
| `StockTransaction` | Type (StockIn/StockOut/Adjustment/Sale/Return/Mortality), Quantity, UnitCost, Reference, Notes, CreatedAt | N–1 Product, ApplicationUser |
| `Supplier` | Name, ContactPerson, Phone, Email, Address, Notes, IsActive | 1–N Products, Purchases |
| `Purchase` | PurchaseNumber, PurchaseDate, TotalAmount, AmountPaid, Status | N–1 Supplier; 1–N PurchaseItems |
| `PurchaseItem` | Quantity, UnitCost, LineTotal | N–1 Purchase, Product |

Stock is **never overwritten**: every movement is a `StockTransaction` row and
`Product.StockQuantity` is updated in the same transaction.

### Billing & expenses

| Entity | Key fields | Relationships |
| --- | --- | --- |
| `Invoice` | InvoiceNumber (unique), InvoiceDate, DueDate, SubTotal, DiscountAmount, TaxRate, TaxAmount, TotalAmount, AmountPaid, BalanceDue, Status | N–1 Customer; 1–N InvoiceItems, Payments |
| `InvoiceItem` | ItemType (Product/Service), Description, Quantity, UnitPrice, Discount, LineTotal | N–1 Invoice, Product?, Service? |
| `Payment` | Amount, PaidOn, Method, Reference | N–1 Invoice, ApplicationUser |
| `Expense` | Category, Amount, ExpenseDate, Description, PaymentMethod, ReceiptReference | 1–N (no parent) |

Payment status is derived from paid total vs invoice total (Unpaid / PartiallyPaid / Paid).

### Cross-cutting

| Entity | Purpose |
| --- | --- |
| `Notification` | In-app alerts: new bookings, overdue maintenance, low stock, unpaid invoices |
| `AuditLog` | Actor, action, entity, timestamp — powers the dashboard "recent activity" feed |

### Suggested indexes

- `Customer(Phone)`, `Customer(Email)` — lookup and duplicate prevention.
- `Appointment(AppointmentDate, Status)`, `Appointment(ReferenceNumber)` unique.
- `Aquarium(CustomerId)`, `MaintenanceSchedule(NextDueDate, IsActive)`.
- `Product(SKU)` unique, `Product(CategoryId)`, `Product(StockQuantity)` for low-stock queries.
- `StockTransaction(ProductId, CreatedAt)`, `Invoice(CustomerId, InvoiceDate)`,
  `Invoice(Status)`, `Payment(InvoiceId)`, `Expense(ExpenseDate)`.

---

## 4. UI / UX system

- **Palette:** deep navy `#031A28` → `#073D52`, aqua `#14B1C4`, turquoise `#3CCFDD`,
  pale aqua surfaces `#F0FBFD`, white cards, muted slate text. Navy carries structure,
  aqua carries action; nothing else is saturated.
- **Type:** Segoe UI / system sans, tight letter-spacing on headings, generous line height.
- **Shape:** 22 px cards, 999 px pill buttons, hairline `#E2EEF2` borders, layered soft
  shadows, 6 px hover lift.
- **Navigation:** public site uses a transparent-over-hero navbar that turns solid on
  scroll and collapses into a full-width panel on mobile. Admin uses a fixed navy sidebar
  (collapsible to icons) with a light content area.
- **Feedback:** shared alert partial for success/error, validation summaries on every form,
  skeleton/spinner states on async tables, illustrated empty states, 404 page.
- **Data display:** Bootstrap tables wrapped in search/sort/paginated panels; Chart.js
  canvases on the dashboard and reports.
- **Accessibility:** semantic landmarks, visible focus rings, `aria-label`s on icon-only
  controls, AA contrast on text, `prefers-reduced-motion` respected.

---

## 5. Development roadmap

| Phase | Scope | Status |
| --- | --- | --- |
| 1 | Solution setup, SQL Server connection, Identity schema, ocean theme, public layout + navigation, home page and public pages | **Implemented** |
| 2 | Login/logout, role-based authorization, admin shell (collapsible sidebar), staff accounts, dashboard cards and charts from SQL Server | **Implemented** |
| 3 | Customer management (CRM): list with search + pagination, create/edit forms, customer profile page | **Implemented** |
| 4 | Services catalogue, appointment booking with slot/technician conflict checks, public booking form | **Implemented** |
| 5 | Aquarium & tank management, equipment, inhabitants, water parameters | Planned |
| 6 | Maintenance schedules, records, reminders, overdue tracking | Planned |
| 7 | Products, categories, stock transactions, suppliers' product links, fish/livestock + mortality | Planned |
| 8 | Suppliers, purchases and purchase-driven stock-in | Planned |
| 9 | Invoices, payments, expenses, printable invoices | Planned |
| 10 | Reports, notifications, final UI polish, seed/demo data | Planned |

Each phase ends with `dotnet build`, a database migration applied, and a manual check of
the affected pages before moving on.

---

## 6. Database & running the project

This machine uses **SQL Server Express** on instance `7RU7H\SQLSERVER` with SQL authentication.

| Setting | Value |
| --- | --- |
| Server | `7RU7H\SQLSERVER` |
| Database | `AquaNepalDb` |
| Login | `gun` (sysadmin) |
| Password | stored in .NET user-secrets — never in `appsettings.json` |

The connection string lives in user-secrets for the `AquaNepal.Web` project:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
  "Server=7RU7H\SQLSERVER;Database=AquaNepalDb;User Id=gun;Password=<password>;MultipleActiveResultSets=true;TrustServerCertificate=True" \
  --project AquaNepal.Web
```

`appsettings.json` keeps the LocalDB connection string as a fallback for a machine without
this SQL Server instance. In Development the user-secret value overrides it and the app
applies pending migrations at startup.

### Run

```bash
cd D:\AquaNepal
dotnet tool restore                       # restores the pinned dotnet-ef tool
dotnet ef database update --project AquaNepal.Web   # only needed for a fresh database
dotnet run --project AquaNepal.Web
```

Connection string values are resolved in this order: user-secrets (Development) →
`appsettings.Development.json` → `appsettings.json`.

### Inspect the database

In SSMS connect to **`7RU7H\SQLSERVER`** with **SQL Server Authentication**, login `gun`,
then open **Databases → AquaNepalDb → Tables**. The same database is what the running app
uses, so anything you change there is visible in the app.

## 7. Tests

`tests/AquaNepal.Tests` is an xUnit project that runs against the real application:

```bash
cd D:\AquaNepal
dotnet test AquaNepal.slnx
```

| Test file | Covers |
| --- | --- |
| `Validation/ViewModelValidationTests` | Login and staff form validation (required fields, email format, password length, password match) |
| `Services/PublicContentServiceTests` | Public site content: service count, gallery asset paths, FAQ completeness |
| `Integration/AuthenticationTests` | Anonymous access redirects, sign-in with wrong/valid credentials, sign-out, anti-forgery |
| `Integration/AuthorizationAndStaffTests` | Technician can open the dashboard but is denied staff management; admin can create a staff account with a role; invalid input is rejected |
| `Services/PhoneNumberNormalizerTests` | Nepali phone formats (+977, 00977, spaces, dashes, trunk 0) normalise to one comparison key; mobiles must be 10 digits, landlines 8–9 |
| `Services/CustomerServiceTests` | Customer rules: trimmed storage, duplicate phone rejection across formats, search across name/phone/email/city, pagination, update conflicts, activate/deactivate |
| `Integration/CustomerManagementTests` | Customer HTTP flows: anonymous redirect, create + profile page, list search, duplicate phone error, invalid form, edit + deactivate, role restrictions (technician denied, manager allowed) |
| `Services/ServiceCatalogueServiceTests` | Catalogue rules: trimmed values, unique slugs, updating a service, pausing removes it from booking options, search |
| `Services/AppointmentServiceTests` | Booking rules: end time from duration, overlapping technician slots rejected, back-to-back and other-technician slots allowed, cancelled slots reusable, past dates and paused services rejected, status life cycle, completed bookings locked, filtering, public booking customer reuse |
| `Integration/AppointmentBookingTests` | Appointment HTTP flows: anonymous redirect, book + confirm, conflict error, public request and confirmation page, invalid public form, technician may open appointments but not the service catalogue |
| `Integration/PublicFormProtectionTests` | Public write forms: every form renders its honeypot and timing token, honeypot-filled or token-less order/checkout/booking/quote/feedback/review posts are dropped before storage, and the shared per-IP limit answers `429` with `Retry-After` and an explanation page after ten submissions a minute |
| `Services/FormGuardTests` | Timing guard rules: missing, tampered, foreign-key, too-quick and stale tokens rejected; a normal token accepted; the guard can be switched off |
| `Integration/OperationsTests` | Health probes (`/health/live` without the database, `/health/ready` with it), the request-id header, and the daily digest email content |

Integration tests host the real pipeline (routing, Identity, authorization, antiforgery, Razor views)
through `WebApplicationFactory<Program>` with the EF Core provider swapped to an in-memory SQLite
database, so `dotnet test` never touches the SQL Server development database. The switch is controlled
by `Database:ApplyMigrationsOnStartup`, which the test host sets to `false`.

---

## 8. Order and delivery settings

The shop's delivery rules live in the `Orders` section of
`AquaNepal.Web/appsettings.json`. That file is kept as **strict JSON — no comments** — so
editors, `jq` and deployment tooling can always parse it; the explanation lives here
instead.

| Key | Default | What it does |
| --- | --- | --- |
| `Orders:DeliveryFee` | `200` | Flat charge, in NPR, added to delivery orders. Pickup always costs nothing. |
| `Orders:FreeDeliveryThreshold` | `5000` | Delivery is free from this order value upward. |
| `Orders:DeliveryCities` | `""` (empty) | Opt-in delivery area. Empty means delivery is offered everywhere. |

### Changing the free-delivery threshold

`FreeDeliveryThreshold` is compared against the item subtotal (before the delivery fee), so
a subtotal **greater than or equal to** the threshold is delivered free. Set it to `0` to
switch the offer off, in which case `DeliveryFee` is always charged. Values are read at
startup, so recycle the app after editing.

One setting drives three places, which all read the same value:

- the product and checkout pages, which show "Delivery adds NPR 200 and is free on orders
  over NPR 5,000" (`Views/Shared/_DeliveryHint.cshtml`);
- the cart page, which nudges "Add NPR X more to your cart to get free delivery" and hides
  that line when the threshold is `0` or already met;
- the checkout summary, which shows `Free` instead of the fee once the cart qualifies.

Orders keep the fee they were quoted at checkout, so changing the threshold only affects
new orders.

### Configuring the delivery area (optional)

`DeliveryCities` takes comma-separated city names. It is **empty by default, which means
delivery is offered everywhere** — leaving it unset never refuses an order. Fill it in only
when the business actually restricts delivery:

```json
"DeliveryCities": "Kathmandu, Lalitpur"
```

A filled-in list makes both order paths (single product and cart checkout) refuse a
delivery order whose `City` is not on it, and the product and checkout pages then list the
covered cities under the address field. Matching is case-insensitive and exact after
trimming, so "kathmandu" matches "Kathmandu" but an abbreviation such as "KTM" does not.
Pickup orders are never affected. Set the value back to `""` to accept every address
again.

Environment variables override the file, so a rule can be tried without editing JSON:

```bash
Orders__DeliveryCities="Kathmandu, Lalitpur" dotnet run --project AquaNepal.Web
```

Order and delivery rules are covered by `Services/OrderServiceTests` (threshold at, above
and below the boundary; empty area accepts any city; a filled-in area rejects and accepts
accordingly).

---

## 9. Email and customer confirmations

Every public write form answers with a reference, and that reference is now also emailed:
placing an order, booking a visit or requesting a quote sends the customer a confirmation
and copies the business. A new feedback entry or product review sends the business a short
notice, because those wait for approval before they appear on the site.

`Services/IEmailSender.cs` implements three providers behind one interface:

| `Email:Provider` | What it needs | When to use it |
| --- | --- | --- |
| `smtp` (default) | `Host`, `Port`, `UserName`, `Password`, `EnableSsl` | Any mailbox that offers SMTP, including cPanel and Google Workspace. |
| `resend` | `ApiKey` | Hosts that block outbound SMTP ports. |
| `brevo` | `ApiKey` | Same, with Brevo's transactional plan. |

All three need `FromAddress` (and use `FromName`), and every message carries a plain-text and
an HTML body built by `Services/EmailTemplates.cs`.

`Email:Enabled` is now `true` in `appsettings.json`, so every order, booking and quote that
carries an email address sends a confirmation. The shipping values in that file are
placeholders: `Host` is `smtp.example.com` and `UserName` and `Password` are empty. Until the
real mailbox details are filled in, a send fails, the reason is logged, and the customer
still gets the confirmation page. The app validates the section at startup: if it is enabled
while `FromAddress` or the provider's credentials are missing, the process refuses to start
with a message naming the missing key rather than silently dropping confirmations.

Non-secret values (`Enabled`, `Provider`, `Host`, `Port`, `FromAddress`, `FromName`,
`AdminAddress`) can sit in `appsettings.json`. Put the password or API key in user-secrets or
an environment variable, never in `appsettings.json`:

```bash
dotnet user-secrets set "Email:Host" "smtp.gmail.com" --project AquaNepal.Web
dotnet user-secrets set "Email:UserName" "orders@aquanepal.com" --project AquaNepal.Web
dotnet user-secrets set "Email:Password" "<app password>" --project AquaNepal.Web
```

A customer who checks out without an email address gets no message, because the address is
optional at checkout; the business copy still goes to `AdminAddress`.

`Email:AdminAddress` receives the business copy, stock-restock mail, the low-stock digest
and the daily digest. It falls back to `SiteInfo:Email` when empty.

Sending never runs inside the visitor's request. A confirmation is written to a bounded
in-memory queue (`Services/EmailQueue.cs`) and a background worker
(`Services/QueuedEmailService.cs`) drains it one message at a time in its own scope, so the
order page returns as soon as the order is saved and a hung mail server cannot delay it.
SMTP also gets a hard timeout, `Email:TimeoutSeconds` (default 10 seconds, clamped to 2–60),
because the built-in `SmtpClient` otherwise waits 100 seconds on a server that connects and
then says nothing.

Sending is best effort: a failure is logged with the provider's reason and the customer still
sees their confirmation page, so a mail outage never loses an order. Messages still queued
when the process stops are lost; the order itself is already in the database and in the admin
area.

## 10. Monitoring, health probes and request ids

| Endpoint | Answers | Use |
| --- | --- | --- |
| `/health/live` | `Healthy` unconditionally | Load balancers and uptime checks that must not query the database. |
| `/health/ready` | `Healthy` only when `DatabaseHealthCheck` can open a connection (5s limit) | Readiness gating; stop sending traffic when the database is down. |

Both are anonymous. Every response carries `X-Request-Id` (`TraceIdentifier`), and the error
page shows the same value, so a customer can quote it and the matching `Unhandled exception
for {Method} {Path} (request …)` log line can be found. Responses that take over two seconds
or return 5xx are logged as warnings.

`appsettings.Production.json` switches the console logger to structured JSON with UTC
timestamps, which is what container log collectors expect. If the app runs behind a proxy,
list that proxy's address in `Proxy:KnownProxies` so `X-Forwarded-For` and
`X-Forwarded-Proto` are honoured; with the list empty only loopback is trusted, which stops
a visitor spoofing their address and escaping the per-IP rate limit.

## 11. Public form protection

Three layers guard the order, checkout, booking, quote, feedback, review and stock-alert
forms, and all are covered by `Integration/PublicFormProtectionTests`:

1. **Honeypot** — the `Website` field is invisible to people; a filled-in one is silently
   accepted and dropped.
2. **Timing guard** — `FormGuardTagHelper` writes a data-protected timestamp into every
   posting form; `[ValidateFormGuard]` rejects a post that is missing it, is under
   `AntiSpam:MinSubmitSeconds` old (3 by default) or older than
   `AntiSpam:MaxAgeMinutes` (120). Tokens survive a restart because they use the app's
   data-protection keys. Switch the guard off with `AntiSpam:Enabled=false`.
3. **Rate limit** — ten submissions a minute per address. The refusal is a branded page
   that says how long to wait, with a `Retry-After` header, instead of a bare `429`.

## 12. Daily staff digest

`DigestBackgroundService` runs inside the web process and sends one summary each morning at
`Digest:Hour`/`Digest:Minute` in `Digest:TimeZoneId` (07:00 `Asia/Kathmandu` by default):
today's confirmed visits, bookings and orders waiting for a call, new quote requests,
feedback and reviews awaiting approval, and products at or below their low-stock threshold.
It goes to `Email:AdminAddress` through the same sender, so it needs email configured to
arrive.

| Key | Default | What it does |
| --- | --- | --- |
| `Digest:Enabled` | `true` | Turns the scheduled send on or off. |
| `Digest:Hour` / `Minute` | `7` / `0` | Local send time. |
| `Digest:TimeZoneId` | `Asia/Kathmandu` | Time zone for the send time and the "today" in the email. |

The last-sent date is held in memory, so a restart after 07:00 can send the digest a second
time that day. That is a deliberate trade for not adding a scheduler table; the digest is a
summary, not an alert, so a duplicate is harmless.
