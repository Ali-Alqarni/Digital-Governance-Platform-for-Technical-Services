# Digital Governance Platform for Technical Services

Graduation Project II (CPIS-499), Information Systems, FCIT, King Abdulaziz University.
Ali Abdullah Alqarni and Osama binkhamis. Supervisor: Prof. Muhammad Sher Ramzan.

This repository implements the GP1 design (report `gb7_3.pdf`): a single governed platform for technical support tickets, lab and facility bookings, facility and asset readiness, an AI troubleshooting assistant, and QR labels on equipment. It runs as a web portal and as an installable mobile app (PWA).

## Technology (report §4.1.2)

| Layer | Choice |
|---|---|
| Backend | ASP.NET Core 10 Web API (C#), REST, JWT authentication, role-based access |
| Database | PostgreSQL via Entity Framework Core (migrations in `src/Dgp.Api/Data/Migrations`) |
| Frontend | HTML, CSS, JavaScript and Bootstrap 5, served by the API from `wwwroot` |
| Mobile | Installable PWA: bottom tab bar, camera QR scanning, offline ticket drafts |
| AI assistant | Retrieval over the knowledge base, with optional Claude (Anthropic C# SDK) for conversational replies |
| Tests | xUnit integration tests against the real API (`tests/Dgp.Tests`) |

## Running it

### Option A: PostgreSQL (the configuration described in the report)

1. Install PostgreSQL 16 or newer from https://www.postgresql.org/download/windows/ and remember the password you set for the `postgres` user.
2. Create the database user and database. In **SQL Shell (psql)**, signed in as `postgres`:
   ```sql
   CREATE USER dgp WITH PASSWORD 'dgp_dev_password';
   CREATE DATABASE dgp OWNER dgp;
   ```
3. Run the app:
   ```bash
   dotnet run --project src/Dgp.Api --launch-profile postgres
   ```
   On first start the app applies the migrations and seeds the demo data.

### Option B: no install (SQLite development fallback)

```bash
dotnet run --project src/Dgp.Api --launch-profile "sqlite (no install)"
```

Either way, open **http://localhost:5080**.

### Demo accounts

All demo accounts use the password defined in `src/Dgp.Api/Data/SeedData.cs` (`DemoPassword`).

| Username | Role | Persona from the report |
|---|---|---|
| `student1`, `student2` | Student | Faisal Al-Qahtani |
| `academic1`, `academic2` | Academic Staff | Dr. Rawan Al-Mutairi |
| `tech1`, `tech2` | Technical Staff | Fahad Al-Harbi |

Seeding only runs in Development (`Seed:Enabled`) and only on an empty database.

### Demo QR codes

Each room and asset has a label code. You can type a code on the **Scan** page or open `http://localhost:5080/#/qr/<code>`. Examples: `a-prj-101` (projector, LAB-101), `a-prn-201` (printer), `f-lab-102` (Networks Lab). Technical staff can print every label from **Facilities → Print QR labels**.

> Browsers only allow camera access on HTTPS or `localhost`. To test scanning from a phone, put the app behind HTTPS (for example a reverse proxy or tunnel) and set `App:BaseUrl` to that address so printed labels point to it.

### Enabling Claude for the assistant (optional)

Without an API key the assistant still works: it suggests the best-matching knowledge-base article step by step. With a key, Claude writes the replies, grounded only in the retrieved article.

```bash
cd src/Dgp.Api
dotnet user-secrets init
dotnet user-secrets set "Ai:ApiKey" "<your Anthropic API key>"
```

`Ai:Enabled` is already `true` in Development. The model is set in `appsettings.json` (`Ai:Model`, default `claude-opus-5-5`). Never commit a key.

### Tests

Unit and integration tests (45 tests, SQLite, about 6 seconds):

```bash
dotnet test
```

### System tests on PostgreSQL

`tests/system/e2e.mjs` runs the 29 system test cases of report Table 6.4 against the running application and measures response times. It needs Node.js 18 or newer. It creates tickets, bookings and chats, so point the application at a separate schema first, never at the demo data:

1. Create the schema (in SQL Shell, signed in as `dgp` on database `dgp`):
   ```sql
   CREATE SCHEMA e2e;
   ```
2. Start the application on that schema (migrations and demo data are created there automatically):
   ```bash
   dotnet run --project src/Dgp.Api --launch-profile postgres -- --ConnectionStrings:Postgres "Host=localhost;Port=5432;Database=dgp;Username=dgp;Password=dgp_dev_password;Search Path=e2e" --RateLimits:LoginPerMinute 1000 --RateLimits:ChatPerMinute 1000
   ```
3. In a second terminal:
   ```bash
   node tests/system/e2e.mjs http://localhost:5080
   ```
4. Stop the application and remove the test data:
   ```sql
   DROP SCHEMA e2e CASCADE;
   ```

Results are printed and saved to `tests/system/results.json`.

## Project structure

```
src/Dgp.Api/
  Domain/            Entities and enums (ERD, report Fig. 4.2)
  Data/              AppDbContext, migrations, demo seed
  Services/          Business rules: tickets, bookings, facilities, QR, knowledge base, chatbot, reports, SLA, audit
  Controllers/       REST endpoints (thin; delegate to services)
  Infrastructure/    Error handling, roles, shared helpers
  wwwroot/           Web and PWA client (js/views/* = one file per module)
tests/Dgp.Tests/     Integration and unit tests
```

## Requirements traceability (report Table 3.4)

| FR | Where it is implemented |
|---|---|
| 1–3 Authentication, three roles, RBAC | `Services/AuthService.cs`, `Program.cs` (JWT), `[Authorize(Roles=…)]` on controllers, ownership checks in services |
| 4–5 Submit tickets, required fields | `TicketDtos.cs` (validation), `TicketService.CreateAsync` |
| 6, 31 Attachments: 5 files, 10 MB, type/content validation, previews | `Services/AttachmentStorage.cs`, `TicketService.AddAttachmentsAsync`, drag-and-drop in `views/tickets.js` |
| 7 Unique ticket id | `TCK-YYYY-NNNNN` in `TicketService.SaveWithNumberAsync` |
| 8–13 Lifecycle, tracking, queue, updates, closure with resolution summary | `TicketService` (`StaffTransitions`, `ChangeStatusAsync`, `ConfirmClosureAsync`, `ReopenAsync`) |
| 14 Feedback | `TicketService.SubmitFeedbackAsync` |
| 15–21 Booking requests, calendar, conflict prevention, decisions with reason, history | `Services/BookingService.cs`, `views/bookings.js` |
| 22 Dashboards | `Services/ReportService.cs` (MTTR, SLA compliance, backlog ageing, reopen rate, workload, recurring assets, utilisation, chatbot deflection) |
| 23 Notifications | `NotificationService`, `NotificationsController`, bell menu in `app.js` |
| 24 Search and filters | `TicketQuery` and `BookingQuery`, list views |
| 25 Assign and reassign | `TicketService.AssignAsync` |
| 26 Readiness | `FacilityService.UpdateReadinessAsync` (history and notifications to owners of upcoming bookings) |
| 27–28 AI chatbot and pre-filled ticket | `Services/ChatbotService.cs`, `KnowledgeBaseService.cs`, `LlmClient.cs`, `views/chat.js` |
| 29 QR codes | `Services/QrService.cs`, `QrController`, `views/scan.js` |
| 30 Mobile interface | PWA: `manifest.webmanifest`, `sw.js`, tab bar in `app.js` / `app.css` |
| NFR2 Auditability | `AuditService`, recorded in the same transaction as each change; viewable at `#/audit` |

Cross-module rules from the GP1 findings:
- A ticket cannot be resolved without a resolution summary.
- A booking for a **Not Ready** facility needs an explicit, audited override to be approved.
- Marking a facility **Not Ready** notifies owners of approved bookings in the next 14 days.
- Approving a booking with special requirements opens a linked preparation ticket.
- Resolving a ticket on an asset adds an entry to that asset's maintenance history.
- Escalated chats link to the ticket, so technicians read the transcript instead of asking again.
