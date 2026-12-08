# AbsencePlanning

AbsencePlanning is a web-based absence and vacation planning system. It provides employees with tools to request vacation and follow their balances, while accountants review absence requests and SystemOwners manage user accounts and monthly accrual runs.

This repository contains a React client and an ASP.NET Core API backed by PostgreSQL.

> **Project status:** The main workflows are implemented, but this is an active exam project.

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

## Features

### Employee

 - Submit vacation requests and preview the requests before submission.
 - View vacation balances and the projected balances for a future date.
 - View personal monthly accrual history.
- View the shared absence calendar.
- Receive notifications, including decisions on vacation requests and deadline reminders.
- See the status of submitted requests.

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
│       ├── Components/     # Shared UI components
│       └── Pages/          # Employee, accountant and admin pages
├── server/
│   ├── API/                # HTTP controllers, endpoints and startup
│   ├── Infra/              # Database access, entities and DTOs
│   ├── Service/            # Business rules and calculations
│   └── Service.Tests/      # xUnit unit tests
├── .github/workflows/      # Fly.io deployment workflow
├── Dockerfile              # Multi-stage client/server build
├── fly.toml                # Fly.io application configuration
└── AbsencePlanning.slnx
```

The backend separates HTTP concerns, infrastructure/database access, and business logic. The client contains role-specific page routes and shared layout components.

## Roles and authorization



## Current project state

## Deployment

## Getting started

## Configuration

## Testing strategy

The backend uses xUnit and follows a unit-testing approach for business logic. The test project is `server/Service.Tests`.

The current tests cover areas including:

- Accrual periods, monthly calculations, employment start/end proration, leap years, rule changes, missing rules, missing schedules and invalid months.
- Accrual planning, ordering, duplicate-credit handling, skipped/failed statuses, summaries and running totals.
- Approval assessment and vacation request evaluation.
- Vacation balance calculation and work schedule calculation.

The test suite focuses on deterministic business rules and calculation edge cases. The tests use test data and fixed dates where needed rather than depending on a live database.


## Project progression

We used GitHub Issues and pull requests to split work into feature areas and merge them into the main branch. Examples from the repository history include login and password hashing, database setup, calendar/accounting requirements, approval flows, SystemOwner account management, accountant/admin pages, accrual calculations, and notifications.

## Sustainability

## Further work

Given more development time, the following work should be prioritized:

## AI disclosure

AI was used as a development assistant. The purpose was to support implementation and review, not to replace understanding or verification by the project team.

### Brainstorming

AI was used for brainstorming and exploring implementation approaches where relevant. We remained responsible for selecting the final design and requirements.

### Feedback and code review

AI was used to review parts of the codebase and provide feedback on code quality, maintainability, and potential improvements. The AI-assisted review focused on identifying areas for refactoring, suggesting best practices, and ensuring adherence to coding standards.

### AI-generated files

The accrual unit-test has had it's test data created by AI. The tests are located in:

- `server/Service.Tests/AccrualCalculatorTests.cs`
- `server/Service.Tests/AccrualPlannerTests.cs`
