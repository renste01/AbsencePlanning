# AbsencePlanning

AbsencePlanning is a web-based absence and vacation planning system. It provides employees with tools to request vacation and follow their balances, while accountants review absence requests and SystemOwners manage user accounts and monthly accrual runs.

This repository contains a React client and an ASP.NET Core API backed by PostgreSQL.

### Deployment Links
#### Client: https://absence-planning.fly.dev/
#### Swagger/API: https://absence-planning.fly.dev/swagger/

> **Project status:** The main workflows are implemented, but this is an active exam project.

___

## Contents

- [Features](#features)
- [Architecture and technology](#architecture-and-technology)
- [Roles and authorization](#roles-and-authorization)
- [Current project state](#current-project-state)
- [Deployment](#deployment)
- [Getting started](#getting-started)
- [Configuration](#configuration)
- [Testing strategy](#testing-strategy)
- [Project progression](#project-progression)
- [Sustainability](#sustainability)
- [Further work](#further-work)
- [AI disclosure](#ai-disclosure)

_____

## Features

### Employee

- Submit vacation requests and preview the requests before submission.
- View vacation balances and projected balances for a future date.
- View personal monthly accrual history.
- View the shared absence calendar.
- Receive notifications, including decisions on vacation requests and deadline reminders.
- See the status of their vacation requests and request cancellation of approved vacation.
- Request a transfer of hours between eligible periods; an Accountant must approve it.

### Accountant

- View pending and previously processed approval items.
- Review vacation requests, cancellation requests, and vacation balance transfers.
- Approve or reject requests. A rejection requires a reason.
- Review validation warnings and relevant absence information.
- View the shared calendar.

### SystemOwner

- Create and manage user accounts.
- Assign the Employee, Accountant, and SystemOwner roles.
- Change supported account passwords.
- Preview and run monthly vacation accrual calculations.

### Vacation accrual

The accrual implementation calculates monthly hours based on the employee's employment dates, work schedule, and the active holiday rule. It handles partial months, changing rules, missing schedules, and the two vacation account types represented in the application:

- Weeks 1–5, using the September–August holiday year.
- Week 6, using the calendar year.

The API includes a preview operation and a run operation. The planner identifies already-credited periods to avoid crediting the same employee/account twice.

______________

## Architecture and technology

| Area | Technology |
|---|---|
| Frontend | React 19, TypeScript, React Router |
| Frontend tooling/runtime | Bun |
| Backend | ASP.NET Core Web API, .NET 10 |
| API documentation | NSwag / Swagger UI |
| Database | PostgreSQL |
| Data access | LinqToDB, Npgsql |
| Authentication | JWT bearer tokens |
| Backend tests | xUnit |
| Deployment | Docker, Fly.io, GitHub Actions |

### Repository structure

```text
AbsencePlanning/
├── client/                 # React and TypeScript application
│   └── src/
│       ├── Api/            # Client-side API calls
│       ├── Components/     # Shared UI components
│       └── Pages/          # Employee, accountant and admin pages
├── server/
│   ├── API/
│   │   ├── Controllers/    # HTTP controllers
│   │   └── BackgroundServices/
│   ├── Infra/
│   │   ├── Database/
│   │   ├── Dtos/
│   │   ├── Entities/
│   │   └── Repositories/
│   ├── Service/            # Business logic grouped by feature
│   └── Service.Tests/      # xUnit unit tests
├── .github/workflows/      # Fly.io deployment workflow
├── Dockerfile              # Multi-stage client/server build
├── fly.toml                # Fly.io application configuration
└── AbsencePlanning.slnx
```

The backend separates HTTP concerns, infrastructure/database access, and business logic. Service code is grouped into feature folders such as `Accrual`, `Approvals`, `Authentication`, `VacationBalances`, and `VacationRequests`. The client contains role-specific page routes and shared layout components.
_________

## Roles and authorization

The system has three roles. A role is stored on the `UserAccount` row, is written into the JWT as a role claim when the user logs in, and is checked by ASP.NET Core on every request to a protected endpoint. Every person in the organization has exactly one employee record and one user account. The Accountant and SystemOwner are ordinary employees who hold an extra role.

| Role | Intended purpose |
|---|---|
| Employee | Request vacation, follow own balances and accrual history, see the shared calendar, receive notifications |
| Accountant | Approve or reject vacation requests, cancellation requests and balance transfers, register holiday obstacles such as illness during vacation |
| SystemOwner | Create and manage user accounts, change passwords for supported accounts, preview and run monthly accrual |

### Authorization policies: who can access what

The table shows what the code enforces today. Access is granted with `[Authorize]` attributes on controllers. The diagnostic `/db-test` endpoint also requires authentication.

| Endpoint | Who may call it |
|---|---|
| `POST /api/auth/login` | Anyone (anonymous) |
| `POST /api/auth/register` | SystemOwner |
| `GET/POST/PUT/DELETE /api/users`, `PUT /api/users/{id}/password` | SystemOwner |
| `GET /api/accrual/mine` | Any logged-in user, returns only the caller's own history |
| `POST /api/accrual/preview`, `POST /api/accrual/run` | SystemOwner |
| `GET /api/notifications`, `GET /api/notifications/unseen-count`, `POST /api/notifications/{id}/seen`, `POST /api/notifications/seen-all` | Any logged-in user |
| `GET /api/vacation-obstacles/{vacationRequestId}`, `POST /api/vacation-obstacles` | Accountant |
| `GET /api/vacation-balance`, `GET /api/vacation-balance/projection`, `GET/POST /api/vacation-balance/transfers` | Any logged-in user; employee-scoped data uses the employee ID from the JWT |
| `GET /api/vacation-requests/mine`, `POST /api/vacation-requests/preview`, `POST /api/vacation-requests`, `POST /api/vacation-requests/{id}/cancellation` | Any logged-in user; requests are made for the employee ID from the JWT |
| `GET /api/approvals`, `POST /api/approvals/{kind}/{id}/approve`, `POST /api/approvals/{kind}/{id}/reject` | Accountant; the acting account ID is taken from the JWT |
| `GET /api/calendar` | Any logged-in user; all employees may see planned vacation |
| `GET /db-test` | Any logged-in user |

The intended policy, taken from the case clarifications, is:

- Any logged-in employee can see all colleagues' planned vacation in the calendar.
- An employee can only create requests for themselves and see their own balances, projections and accrual history.
- Only the Accountant approves or rejects requests and a rejection always needs a reason.
- Only the SystemOwner creates users and starts accrual runs.
- The Accountant may technically approve a request they made themselves as an employee. This is handled with written documentation inside the organization, not by the system.
- There is exactly one SystemOwner. The API refuses to delete the only SystemOwner account.

### Authentication and password handling

- Users log in with a username and password at `POST /api/auth/login`. The username is trimmed and lower-cased before the lookup.
- Passwords are never stored. The database holds a PBKDF2 hash made with SHA-512, 100,000 iterations, a 128-bit random salt per password and a 256-bit hash. Verification uses a constant-time comparison.
- Passwords must be at least 8 characters, enforced on the server.
- A successful login returns a JWT signed with HMAC-SHA256. It contains the user id, email, user name, role and employee id. The issuer, audience, signature and lifetime are validated on every request, and the token is valid for 7 days.
- The client stores the token in `localStorage` and sends it as a `Bearer` token.
- Employee and Accountant IDs used are used by the API from the JWT rather than accepted from the client as proof of identity.
- The first SystemOwner is created at startup only if no SystemOwner exists and the `Seed:SystemOwnerPassword` setting is present. Its user name is `admin123`. The password is never in the repository.
- No secret is stored in git. The JWT secret, database connection string and seed password are supplied through user secrets locally and Fly.io secrets in deployment. The Fly.io API token is stored as a GitHub Actions secret.
_______

## Current project state
The current project is in a functional state, at least one we are happy with. The current build of the project has log in functionalities that takes you to the right main page, depending on whether you log in as admin, accountant or an employee. The admin has the ability to create new users and can soft delete existing users. The accountant can approve and deny vacation requests, can register if sickness during employees vacations, can see who has vacation and when in the calendar and has and audit log containing all approved requests. Employees can request vacation, see their own vacation requests, can see notifications on whether or not their requests have been approved or denied, as well as see deadline notifications and can also see the calendar. 

The known bugs there are currently is that the deadline notification goes out to all users, including accountants and admins. In the case of the accountants receiving the notification there is a chance the notification is received twice, we do not know how to replicate this bug. 
___________
## Deployment

### How a deploy starts

Every push to `main` or `master` triggers the GitHub Actions workflow in `.github/workflows/fly-deploy.yml`. The workflow runs `flyctl deploy --remote-only`, using the `FLY_API_TOKEN` secret to log in.

### How the app is built

Fly.io builds a Docker image from the `Dockerfile` in the repository root. The build does three things:

1. Builds the client with Bun.
2. Publishes the API in Release mode.
3. Copies the client build into the API's `wwwroot` folder.

Because of this, one ASP.NET Core app serves both the client and the API from the same origin on port `8080`. Client-side routes fall back to `index.html`, while unknown `/api` routes return a `404`.

### Fly.io settings (`fly.toml`)

- HTTPS is enforced.
- The service listens internally on port `8080`.
- Auto-stop and auto-start are on, but one machine always stays running.
- The VM has 1 CPU and 256 MB of memory.
- No health check is configured.

### Limitations

- **The database is not set up automatically.** Neither the Docker image nor the workflow creates or migrates it. A reachable PostgreSQL database with the correct schema must exist before the app starts.
- **No tests run before deploying.** The workflow skips the test suite and the frontend typecheck. The Docker build compiles and publishes the app, but it does not run tests either.
- **The Fly.io setup action isn't pinned.** It is referenced through its `master` branch instead of a fixed release, so it could change without warning.
_________________________

## Getting started

### Prerequisites
 
- .NET 10 SDK
- Bun
- PostgreSQL with the project's schema
- Git
 
### Run the API
 
```bash
git clone https://github.com/renste01/AbsencePlanning.git
cd AbsencePlanning/server/API
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Database=absenceplanning;Username=postgres;Password=<password>"
dotnet user-secrets set "Jwt:Secret" "<random string of at least 32 characters>"
dotnet user-secrets set "Seed:SystemOwnerPassword" "<password for the first SystemOwner>"
dotnet run
```
 
The API listens on `http://localhost:5107`. Swagger UI is available at `http://localhost:5107/swagger`.
 
### Run the client
 
```bash
cd client
bun install
bun dev
```
 
The Bun development server serves the React application on `http://localhost:3000` and forwards every request under `/api` to the API at `http://localhost:5107`, so the client and the API behave as one origin.
 
### Log in
 
Log in with the user name `admin123` and the seed password you configured. Use the SystemOwner pages to create Accountant and Employee users.
 
### Run the tests
 
```bash
dotnet test server/Service.Tests
```
 
### Build the Docker image
 
```bash
docker build -t absenceplanning .
```
_______
## Configuration

The API reads its settings from environment variables. On Fly.io, write them with a double underscore (`__`) where a `:` would normally go. For example, `Jwt:Secret` becomes `Jwt__Secret`.

| Environment variable | Required? | What it does |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | Yes | The connection string for the PostgreSQL database. `ConnectionStrings__Default` also works. |
| `Jwt__Secret` | Yes | The secret key used to sign login tokens (JWTs). Uses a random value of at least 32 characters. |
| `Seed__SystemOwnerPassword` | First setup only | The password for the first admin account. The account is only created if no `SystemOwner` exists yet. |
| `Accrual__AutoRun` | No | Set to `false` to turn off the background accrual service. By default it is on: it catches up when the app starts. |

To set these on Fly.io, use `fly secrets set`. The app name comes from `fly.toml`:

```bash
fly secrets set ConnectionStrings__DefaultConnection="<PostgreSQL connection string>" Jwt__Secret="<random secret of at least 32 characters>" Seed__SystemOwnerPassword="<initial SystemOwner password>" --app absence-planning
```
`FLY_API_TOKEN` is set separately as a GitHub Actions secret, so the workflow is allowed to deploy.
__________
## Testing strategy

The backend uses xUnit and follows a unit-testing approach for business logic. The test project is `server/Service.Tests`.
For this project we have opted to use Test-Later (TL) as our test method.

The current tests cover areas including:

- Accrual periods, monthly calculations, employment start/end proration, leap years, rule changes, missing rules, missing schedules and invalid months.
- Accrual planning, ordering, duplicate-credit handling, skipped/failed statuses, summaries and running totals.
- Approval assessment and vacation request evaluation.
- Vacation balance calculation and work schedule calculation.

The test suite focuses on deterministic business rules and calculation edge cases. The tests use test data and fixed dates where needed rather than depending on a live database.

_______
## Project progression

We used GitHub Issues and pull requests to split work into feature areas and merge them into the main branch. Examples from the repository history include login and password hashing, database setup, calendar/accounting requirements, approval flows, SystemOwner account management, accountant/admin pages, accrual calculations, and notifications. The history has more than 120 commits and 50 pull requests. Feature work happened on separate branches such as `Pages-Accountant-Admin`, `MonthlyAccrualBackend`, `Notifications-front-and-backend` and `IllnessUnderVacation`, and each was merged back through a pull request.
 
### GitHub Project board
 
| Point in time | Screenshot |
|---|---|
| Halfway | <img width="1792" height="610" alt="image" src="https://github.com/user-attachments/assets/11a55ecd-75e6-4b6a-8a75-127c0c9aeb9d" />
| End | <img width="1432" height="737" alt="image" src="https://github.com/user-attachments/assets/669135d7-0a10-4f00-a669-3587aabfe8b0" />

_____

## Sustainability
<img width="529" height="489" alt="image" src="https://github.com/user-attachments/assets/2b09bf2a-4ba3-4392-a036-f5e74765ed36" />
<img width="536" height="279" alt="image" src="https://github.com/user-attachments/assets/6aed69be-22ac-42b4-9221-8b52356e39a0" />

Lighthouse identified a potential saving of approximately 220 KiB through more efficient cache lifetimes and approximately 99 KiB by removing unused JavaScript. Optimising these would reduce the amount of data transferred per page view, and thereby the energy consumed by servers, networks and end-user devices. As few third-party scripts are used, the main improvements would be a better caching strategy and splitting the JavaScript bundle.
This means that the users are downloading code that they dont need yet.

_____

## Further work

Given more development time, the following work should be prioritized:
- Fixing the deadline notifications, so that that they don't run on hard coded data and that admins or accountants can change when the notification should be sent out. Also make it so it runs in the background instead of every time the page is refreshed.
- Adding the ability to mark an employee as dead in the sickness register function.
- Allow employees to see their profile.
- Add the ability for employees to add a profile picture, that can then also be seen when they request vacation.

____

## AI disclosure

AI was used as a development assistant. The purpose was to support implementation and review, not to replace understanding or verification by the project team.
AI was used to help structure this README, but has not written anything in the README otherwise.

### Brainstorming

AI was used for brainstorming and exploring implementation approaches where relevant. We remained responsible for selecting the final design and requirements.

### Feedback and code review

AI was used to review parts of the codebase and provide feedback on code quality, maintainability, and potential improvements. The AI-assisted review focused on identifying areas for refactoring, suggesting best practices, and ensuring adherence to coding standards.

### Debugging and solution solving

AI was used when errors or bugs we did not understand appeared. We used AI to help get to the conclusion of what was causing the problems, and used it to help come up with possible solutions. 


### AI-generated files

Some of the Frontend was made using AI. The places where AI was used is:
- `client/src/Pages/AccountantHomePage.tsx`
- `client/src/Pages/AuditLogPage.tsx`
- `client/src/Pages/AdminHomePage.tsx`
- `client/src/Pages/CalendarPage.tsx`
- `client/src/index.css`

The accrual unit-test has had it's test data created by AI. The tests are located in:

- `server/Service.Tests/AccrualCalculatorTests.cs`
- `server/Service.Tests/ApprovalAuditMapperTests.cs`
- `server/Service.Tests/AccrualPlannerTests.cs`
